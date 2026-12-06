using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal sealed class RdpAxHost : AxHost
    {
        private static Guid? _clsid;

        public RdpAxHost() : base(ResolveClsid().ToString("B"))
        {
            Dock = DockStyle.Fill;
            BackColor = Color.Black;
            TabStop = true;
        }

        public object Ocx
        {
            get { return GetOcx(); }
        }

        public static bool IsAvailable
        {
            get
            {
                try { ResolveClsid(); return true; }
                catch { return false; }
            }
        }

        private static Guid ResolveClsid()
        {
            if (_clsid.HasValue) return _clsid.Value;
            Guid[] candidates =
            {
                new Guid("1DF7C823-B2D4-4B54-975A-F2AC5D7CF8B8"), // RDP Client 11
                new Guid("A0C63C30-F08D-4AB4-907C-34905D770C7D"), // RDP Client 10
                new Guid("8B918B82-7985-4C24-89DF-C33AD2BBFBCD")  // RDP Client 9
            };
            foreach (var guid in candidates)
            {
                object probe = null;
                try
                {
                    Type type = Type.GetTypeFromCLSID(guid, false);
                    if (type == null) continue;
                    probe = Activator.CreateInstance(type);
                    if (probe != null)
                    {
                        _clsid = guid;
                        return guid;
                    }
                }
                catch { }
                finally
                {
                    if (probe != null)
                    {
                        try { Marshal.ReleaseComObject(probe); } catch { }
                    }
                }
            }
            throw new InvalidOperationException("未找到 Microsoft Remote Desktop ActiveX 组件（mstscax.dll）。");
        }
    }

    [ComImport]
    [Guid("C1E6743A-41C1-4A74-832A-0DD06C1C7A0E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMsTscNonScriptable
    {
        void set_ClearTextPassword([MarshalAs(UnmanagedType.BStr)] string value);
        void set_PortablePassword([MarshalAs(UnmanagedType.BStr)] string value);
        [return: MarshalAs(UnmanagedType.BStr)]
        string get_PortablePassword();
        void set_PortableSalt([MarshalAs(UnmanagedType.BStr)] string value);
        [return: MarshalAs(UnmanagedType.BStr)]
        string get_PortableSalt();
        void set_BinaryPassword([MarshalAs(UnmanagedType.BStr)] string value);
        [return: MarshalAs(UnmanagedType.BStr)]
        string get_BinaryPassword();
        void set_BinarySalt([MarshalAs(UnmanagedType.BStr)] string value);
        [return: MarshalAs(UnmanagedType.BStr)]
        string get_BinarySalt();
        void ResetPassword();
    }

    internal sealed class RdpClientSession : IDisposable
    {
        private const int MaxApplyAttempts = 6;
        private const int MinApplyIntervalMs = 400;

        private dynamic _ocx;
        private RdpAxHost _view;
        private DateTime _startedAt;
        private RdpProfile _profile;
        private Control _host;
        private bool _dynamicResolution;
        private bool _focusedView;
        private int _lastDesktopWidth;
        private int _lastDesktopHeight;
        private RdpEventSink _eventSink;
        private int _actualWidth;
        private int _actualHeight;
        private int _targetWidth;
        private int _targetHeight;
        private int _appliedWidth;
        private int _appliedHeight;
        private int _applyAttempts;
        private DateTime _lastApplyAttempt;

        public TileState State { get; private set; }
        public string LastError { get; private set; }
        public string LastErrorDetail { get; private set; }
        public int LastErrorCode { get; private set; }
        public string ProfileId { get; private set; }
        public RdpAxHost View { get { return _view; } }
        public DateTime StartedAt { get { return _startedAt; } }
        public bool IsDynamicResolution { get { return _dynamicResolution; } }

        public event EventHandler ResolutionChanged;

        /// <summary>
        /// 当前远程会话的分辨率（宽×高）。优先使用 OnRemoteDesktopSizeChange
        /// 事件返回的远程实际生效分辨率；没有事件时回退到请求值。
        /// </summary>
        public string CurrentResolution
        {
            get
            {
                int w = _actualWidth > 0 ? _actualWidth :
                    (_lastDesktopWidth > 0 ? _lastDesktopWidth : (_profile == null ? 1920 : _profile.DesktopWidth));
                int h = _actualHeight > 0 ? _actualHeight :
                    (_lastDesktopHeight > 0 ? _lastDesktopHeight : (_profile == null ? 1080 : _profile.DesktopHeight));
                return w + "×" + h;
            }
        }

        public RdpClientSession()
        {
            State = TileState.Disconnected;
            LastError = string.Empty;
            LastErrorDetail = string.Empty;
            ProfileId = string.Empty;
        }

        public bool IsRunning
        {
            get { return State == TileState.Connecting || State == TileState.Connected || State == TileState.Disconnecting; }
        }

        public void Start(RdpProfile profile, Control host, string aspectRatio, bool acceptCertificateWarnings, bool focusedView)
        {
            Cleanup();
            _profile = profile;
            _host = host;
            _focusedView = focusedView;
            LastError = string.Empty;
            LastErrorDetail = string.Empty;
            LastErrorCode = 0;
            ProfileId = profile.Id;
            _startedAt = DateTime.Now;
            State = TileState.Connecting;

            try
            {
                _view = new RdpAxHost();
                host.Controls.Add(_view);
                _view.CreateControl();
                _ocx = _view.Ocx;
                if (_ocx == null) throw new InvalidOperationException("远程桌面控件初始化失败。");

                // 订阅远程桌面事件，获取远程会话实际生效的分辨率。
                _actualWidth = 0;
                _actualHeight = 0;
                try
                {
                    _eventSink = new RdpEventSink(_ocx);
                    _eventSink.RemoteDesktopSizeChanged += delegate (int w, int h)
                    {
                        _actualWidth = w;
                        _actualHeight = h;
                        // 远程分辨率真实变化时，同步到我们记录的请求值，避免之后又被旧值覆盖。
                        _lastDesktopWidth = w;
                        _lastDesktopHeight = h;
                        if (ResolutionChanged != null) ResolutionChanged(this, EventArgs.Empty);
                    };
                }
                catch (Exception ex)
                {
                    AppLog.Write("订阅远程桌面事件失败：" + ex.Message);
                }

                try { _ocx.Server = profile.Host; } catch (Exception ex) { throw new InvalidOperationException("无法设置远程主机地址。", ex); }
                try { _ocx.UserName = ParseUserName(profile.Username); } catch { }
                try { _ocx.Domain = ParseDomain(profile.Username); } catch { }
                profile.Normalize();
                try { _ocx.ColorDepth = profile.ColorDepth; } catch { }
                try { _ocx.FullScreen = false; } catch { }
                try { _ocx.StartConnected = 0; } catch { }
                try { _ocx.ConnectingText = "正在连接远程桌面…"; } catch { }
                try { _ocx.DisconnectedText = "连接已断开"; } catch { }

                _dynamicResolution = profile.DisplayMode == "Dynamic";
                // 连接时先按用户配置的“小窗口分辨率”建立会话，放大后再由 UpdateDisplaySize 调整。
                int initialWidth = profile.DesktopWidth;
                int initialHeight = profile.DesktopHeight;
                _lastDesktopWidth = initialWidth;
                _lastDesktopHeight = initialHeight;
                _targetWidth = initialWidth;
                _targetHeight = initialHeight;
                _appliedWidth = initialWidth;
                _appliedHeight = initialHeight;
                _applyAttempts = 0;
                _lastApplyAttempt = DateTime.MinValue;
                try { _ocx.DesktopWidth = initialWidth; } catch { }
                try { _ocx.DesktopHeight = initialHeight; } catch { }

                dynamic advanced = null;
                try { advanced = _ocx.AdvancedSettings9; } catch { }
                if (advanced == null)
                {
                    try { advanced = _ocx.AdvancedSettings2; } catch { }
                }
                if (advanced != null)
                {
                    // 动态分辨率/拉伸模式始终开启 SmartSizing，让远程画面缩放填满控件、不出现滚动条；
                    // 只有滚动条模式关闭。鼠标偏移已通过“连接后不写 DesktopWidth/Height”解决。
                    bool smart = profile.DisplayMode != "Scroll";
                    TrySet(delegate { advanced.SmartSizing = smart; });
                    TrySet(delegate { advanced.RDPPort = profile.Port; });
                    TrySet(delegate { advanced.RedirectClipboard = true; });
                    TrySet(delegate { advanced.RedirectPrinters = false; });
                    TrySet(delegate { advanced.RedirectDrives = false; });
                    TrySet(delegate { advanced.RedirectPorts = false; });
                    TrySet(delegate { advanced.RedirectSmartCards = false; });
                    TrySet(delegate { advanced.RedirectPOSDevices = false; });
                    TrySet(delegate { advanced.RedirectDevices = false; });
                    TrySet(delegate { advanced.DisplayConnectionBar = profile.ShowConnectionBar; });
                    TrySet(delegate { advanced.ConnectionBarShowMinimizeButton = false; });
                    TrySet(delegate { advanced.ConnectionBarShowRestoreButton = false; });
                    TrySet(delegate { advanced.ConnectionBarShowPinButton = false; });
                    TrySet(delegate { advanced.EnableCredSspSupport = true; });
                    TrySet(delegate { advanced.AuthenticationLevel = acceptCertificateWarnings ? 0u : 2u; });
                    // 声音留在远程主机，不通过网络回传。
                    try { advanced.AudioRedirectionMode = 1u; } catch { }

                    // ---- 降低带宽/防止网络被拖垮的关键设置（可在“高级设置”中调整）----
                    // 低带宽模式：关闭远程壁纸、全窗口拖动、菜单动画、主题、光标阴影等
                    // 持续刷新内容，10 台主机长期常驻时可显著降低网络与 CPU 占用。
                    uint perfFlags = RdpConnectionOptions.LowBandwidthMode ? 0x0000006Fu : 0u;
                    TrySet(delegate { advanced.PerformanceFlags = perfFlags; });
                    // 断网/网络抖动时是否自动重连。多台主机时关闭可避免同时反复重连把网络打满。
                    TrySet(delegate { advanced.EnableAutoReconnect = RdpConnectionOptions.AutoReconnect; });
                    TrySet(delegate { advanced.AutoReconnect = RdpConnectionOptions.AutoReconnect; });
                    // 位图缓存/持久缓存，减少重复画面传输。
                    int bitmapPersistence = RdpConnectionOptions.BitmapCache ? 1 : 0;
                    TrySet(delegate { advanced.BitmapPersistence = bitmapPersistence; });
                    TrySet(delegate { advanced.CachePersistenceActive = RdpConnectionOptions.BitmapCache; });
                    // 自动带宽检测（若接口支持）。
                    TrySet(delegate { advanced.BandwidthAutoDetect = true; });
                }

                if (!string.IsNullOrEmpty(profile.Password))
                {
                    var nonScriptable = _ocx as IMsTscNonScriptable;
                    if (nonScriptable == null)
                        nonScriptable = (IMsTscNonScriptable)(object)_ocx;
                    nonScriptable.set_ClearTextPassword(profile.Password);
                }

                _ocx.Connect();
            }
            catch (Exception ex)
            {
                LastErrorCode = ex.HResult;
                LastError = FriendlyError(ex);
                LastErrorDetail = BuildExceptionDetail(profile, ex);
                State = TileState.Error;
                Cleanup();
            }
        }

        /// <summary>
        /// 把放大界面的像素尺寸规整成可用的远程桌面分辨率：限制在控件与配置允许的范围内，
        /// 并向下取偶数，保证远程画面不会比控件大（否则会出现滚动条）。
        /// </summary>
        internal static void NormalizeDynamicSize(int pixelWidth, int pixelHeight, out int width, out int height)
        {
            width = Math.Max(640, Math.Min(7680, pixelWidth));
            height = Math.Max(480, Math.Min(4320, pixelHeight));
            width -= width % 2;
            height -= height % 2;
        }

        public void SetFocusedView(bool focused)
        {
            _focusedView = focused;
        }

        public void UpdateDisplaySize(int pixelWidth, int pixelHeight)
        {
            if (!_dynamicResolution || _ocx == null || State != TileState.Connected) return;

            EnsureSmartSizing();

            int width = pixelWidth;
            int height = pixelHeight;
            if (_view != null && _view.IsHandleCreated)
            {
                Size client = _view.ClientSize;
                if (client.Width > 0 && client.Height > 0)
                {
                    width = client.Width;
                    height = client.Height;
                }
            }

            // 小窗口（屏幕墙）始终以配置的分辨率为准，与控件尺寸无关；
            // 放大查看按放大界面的实际像素尺寸设置，尺寸过小时不发起调整。
            int targetWidth;
            int targetHeight;
            if (_focusedView)
            {
                if (width < 200 || height < 120) return;
                NormalizeDynamicSize(width, height, out targetWidth, out targetHeight);
            }
            else
            {
                // 返回屏幕墙时不改远程分辨率，直接按当前分辨率缩小填充小窗口。
                ShrinkToFit();
                return;
            }

            if (targetWidth != _targetWidth || targetHeight != _targetHeight)
            {
                _targetWidth = targetWidth;
                _targetHeight = targetHeight;
                _applyAttempts = 0;
            }

            if (targetWidth == _appliedWidth && targetHeight == _appliedHeight) return;
            if (_applyAttempts >= MaxApplyAttempts) return;
            if ((DateTime.Now - _lastApplyAttempt).TotalMilliseconds < MinApplyIntervalMs) return;

            _applyAttempts++;
            _lastApplyAttempt = DateTime.Now;
            if (!TryUpdateSessionDisplaySettings(targetWidth, targetHeight)) return;

            _appliedWidth = targetWidth;
            _appliedHeight = targetHeight;
            _applyAttempts = 0;
        }

        private bool TryUpdateSessionDisplaySettings(int width, int height)
        {
            try
            {
                _ocx.UpdateSessionDisplaySettings((uint)width, (uint)height, (uint)width, (uint)height, 0u, 100u, 100u);
            }
            catch (Exception ex)
            {
                // 连接刚建立时远程会话还没准备好，会返回 E_UNEXPECTED；由调用方按间隔重试。
                AppLog.Write("动态分辨率调整失败（" + width + "×" + height + "）：" + ex.Message);
                return false;
            }

            AppLog.Write("动态分辨率已应用：" + width + "×" + height);

            // 事件未到达时标题栏也要跟着放大界面变化，先以本次生效的分辨率显示，
            // 收到 OnRemoteDesktopSizeChange 后再改用远程会话的实际值。
            _lastDesktopWidth = width;
            _lastDesktopHeight = height;
            _actualWidth = 0;
            _actualHeight = 0;

            // 只确保缩放开启，不做 SmartSizing 的 false→true 翻转。
            // 翻转会让画面在“缩放填满”和“1:1 原始像素”之间跳动，
            // 多次翻转就是放大返回时看到的“放大-缩小”循环闪烁的根源。
            EnsureSmartSizing();

            try
            {
                if (_view != null)
                {
                    // 控件必须始终跟随容器，否则返回小窗口后画面仍按放大时的尺寸显示。
                    _view.Dock = DockStyle.Fill;
                    _view.PerformLayout();
                    _view.Refresh();
                }
            }
            catch { }

            try
            {
                bool? smart = ReadSmartSizing();
                AppLog.Write("状态：控件 " +
                    (_view == null ? "-" : _view.ClientSize.Width + "×" + _view.ClientSize.Height + " Dock=" + _view.Dock) +
                    "；SmartSizing=" + (smart.HasValue ? smart.Value.ToString() : "未知") +
                    "；控件回读 " + Convert.ToInt32(_ocx.DesktopWidth) + "×" + Convert.ToInt32(_ocx.DesktopHeight));
            }
            catch { }
            return true;
        }

        private bool? ReadSmartSizing()
        {
            try
            {
                dynamic adv = _ocx.AdvancedSettings9;
                if (adv == null) adv = _ocx.AdvancedSettings2;
                if (adv == null) return null;
                return Convert.ToBoolean(adv.SmartSizing);
            }
            catch { return null; }
        }

        /// <summary>
        /// 返回屏幕墙时直接缩小画面：不改远程分辨率，让当前分辨率的画面
        /// 通过 SmartSizing 缩放填充到小窗口。改分辨率会让控件丢弃缩放，
        /// 必须翻转 SmartSizing 才能重激活，那正是放大-缩小循环闪烁的根源。
        /// </summary>
        public void ShrinkToFit()
        {
            if (!_dynamicResolution || _ocx == null || State != TileState.Connected) return;
            EnsureSmartSizing();
            try
            {
                if (_view != null && _view.IsHandleCreated && _view.Dock != DockStyle.Fill)
                    _view.Dock = DockStyle.Fill;
            }
            catch { }
        }

        /// <summary>
        /// 控件在分辨率切换后可能把 SmartSizing 关掉，画面就会按 1:1 显示并出现滚动条。
        /// 每轮都确认一次，被关闭时重新开启，保证画面始终缩放填满控件。
        /// </summary>
        private void EnsureSmartSizing()
        {
            try
            {
                dynamic adv = _ocx.AdvancedSettings9;
                if (adv == null) adv = _ocx.AdvancedSettings2;
                if (adv == null) return;
                bool enabled;
                try { enabled = Convert.ToBoolean(adv.SmartSizing); }
                catch { return; }
                if (enabled) return;
                AppLog.Write("SmartSizing 被控件关闭，已重新开启以保证画面缩放填满窗口");
                adv.SmartSizing = true;
            }
            catch { }
        }

        private static void TrySet(Action action)
        {
            try { action(); } catch { }
        }

        private static string ParseUserName(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            int slash = value.IndexOf('\\');
            return slash >= 0 ? value.Substring(slash + 1) : value;
        }

        private static string ParseDomain(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            int slash = value.IndexOf('\\');
            return slash > 0 ? value.Substring(0, slash) : string.Empty;
        }

        public bool Poll()
        {
            if (_ocx == null) return false;
            TileState before = State;
            if (State == TileState.Connecting)
            {
                bool connected = false;
                try { connected = Convert.ToInt32(_ocx.Connected) == 1; } catch { }
                if (connected)
                {
                    State = TileState.Connected;
                    LastError = string.Empty;
                }
                else
                {
                    int reason = ReadDisconnectReason();
                    double seconds = (DateTime.Now - _startedAt).TotalSeconds;
                    if (reason > 0 && seconds > 2.0)
                    {
                        LastErrorCode = reason;
                        LastError = DescribeReason(reason);
                        LastErrorDetail = BuildDisconnectDetail(_profile, reason, LastError, seconds);
                        State = TileState.Error;
                        Cleanup();
                    }
                    else if (seconds > 45.0)
                    {
                        LastErrorCode = 0;
                        LastError = "连接超时，请检查主机地址、端口和网络。";
                        LastErrorDetail = BuildDisconnectDetail(_profile, 0, LastError, seconds);
                        State = TileState.Error;
                        Cleanup();
                    }
                }
            }
            else if (State == TileState.Connected)
            {
                bool connected = false;
                try { connected = Convert.ToInt32(_ocx.Connected) == 1; } catch { }
                if (!connected)
                {
                    int reason = ReadDisconnectReason();
                    LastErrorCode = reason;
                    LastError = reason > 0 ? DescribeReason(reason) : "远程会话已断开。";
                    LastErrorDetail = BuildDisconnectDetail(_profile, reason, LastError,
                        (DateTime.Now - _startedAt).TotalSeconds);
                    State = TileState.Error;
                    Cleanup();
                }
            }
            return before != State;
        }

        private int ReadDisconnectReason()
        {
            try { return Convert.ToInt32(_ocx.ExtendedDisconnectReason); }
            catch { return 0; }
        }

        private string BuildExceptionDetail(RdpProfile profile, Exception ex)
        {
            var sb = new StringBuilder();
            sb.AppendLine("主机名称：" + (profile == null ? "-" : profile.DisplayName));
            sb.AppendLine("远程地址：" + (profile == null ? "-" : profile.Endpoint));
            sb.AppendLine("用户名：" + (profile == null || string.IsNullOrEmpty(profile.Username) ? "(未填写)" : profile.Username));
            sb.AppendLine("发生时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("状态：启动远程桌面控件/会话失败");
            if (ex != null)
            {
                sb.AppendLine("异常类型：" + ex.GetType().FullName);
                sb.AppendLine("错误码：0x" + ex.HResult.ToString("X8"));
                sb.AppendLine("详细信息：" + ex.Message);
                if (!string.IsNullOrEmpty(ex.StackTrace))
                {
                    sb.AppendLine();
                    sb.AppendLine("技术堆栈：");
                    sb.AppendLine(ex.StackTrace);
                }
            }
            sb.AppendLine();
            sb.AppendLine("建议：确认 Windows 已安装远程桌面 ActiveX 组件（mstscax.dll），并检查安全软件是否拦截了远程桌面控件。");
            return sb.ToString();
        }

        private string BuildDisconnectDetail(RdpProfile profile, int reason, string summary, double elapsedSeconds)
        {
            var sb = new StringBuilder();
            sb.AppendLine("主机名称：" + (profile == null ? "-" : profile.DisplayName));
            sb.AppendLine("远程地址：" + (profile == null ? "-" : profile.Endpoint));
            sb.AppendLine("用户名：" + (profile == null || string.IsNullOrEmpty(profile.Username) ? "(未填写)" : profile.Username));
            sb.AppendLine("发生时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("状态：连接失败");
            sb.AppendLine("错误码：" + reason + " (0x" + reason.ToString("X8") + ")");
            sb.AppendLine("错误说明：" + summary);
            sb.AppendLine("连接耗时：" + elapsedSeconds.ToString("0.0") + " 秒");
            sb.AppendLine("显示设置：" +
                (profile == null ? "-" :
                    (profile.DisplayMode == "Scroll" ? "滚动条" : (profile.DisplayMode == "Dynamic" ? "动态分辨率" : "拉伸")) + " / " +
                    profile.DesktopWidth + "×" + profile.DesktopHeight + " / " + profile.ColorDepth + " 位"));

            string nativeDetails = CollectNativeDetails(reason);
            if (!string.IsNullOrEmpty(nativeDetails))
            {
                sb.AppendLine();
                sb.AppendLine("远程桌面控件返回：");
                sb.AppendLine(nativeDetails);
            }

            sb.AppendLine();
            sb.AppendLine("排查建议：");
            sb.AppendLine("1. 确认主机 IP、端口和网络可达，目标主机已启用远程桌面。");
            sb.AppendLine("2. 确认用户名、密码、域账号格式正确，账号拥有远程登录权限。");
            sb.AppendLine("3. 检查目标主机是否要求网络级身份验证（NLA）或证书配置。");
            sb.AppendLine("4. 如果目标位于防火墙后，请确认 3389 端口或自定义 RDP 端口已放行。");
            return sb.ToString();
        }

        private string CollectNativeDetails(int reason)
        {
            var lines = new List<string>();
            try
            {
                object a = _ocx.GetErrorDescription((uint)reason, 0u);
                string text = a == null ? string.Empty : Convert.ToString(a);
                if (!string.IsNullOrWhiteSpace(text)) lines.Add(text.Trim());
            }
            catch { }
            try
            {
                object b = _ocx.GetErrorDescription(0u, (uint)reason);
                string text = b == null ? string.Empty : Convert.ToString(b);
                if (!string.IsNullOrWhiteSpace(text) && !lines.Contains(text.Trim())) lines.Add(text.Trim());
            }
            catch { }

            for (uint i = 0; i < 6; i++)
            {
                try
                {
                    object c = _ocx.GetStatusText(i);
                    string text = c == null ? string.Empty : Convert.ToString(c);
                    if (!string.IsNullOrWhiteSpace(text) && !lines.Contains(text.Trim()))
                        lines.Add("GetStatusText(" + i + ")：" + text.Trim());
                }
                catch { }
            }
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        private static string DescribeReason(int reason)
        {
            switch (reason)
            {
                case 1: return "远程桌面连接由客户端主动断开。";
                case 2: return "远程桌面连接已注销。";
                case 3: return "找不到远程主机，请检查 IP 地址或主机名。";
                case 4: return "DNS 解析失败，请检查主机名。";
                case 5: return "远程桌面客户端内存不足。";
                case 6: return "连接超时，请检查端口与网络连通性。";
                case 7: return "身份验证失败，请检查用户名、密码或域设置。";
                case 8: return "安全协商失败，请检查远程桌面的加密和证书设置。";
                case 9: return "访问被拒绝，请确认账号拥有远程登录权限。";
                case 10: return "远程主机无效或未启用远程桌面。";
                case 11: return "客户端配置无效。";
                case 12: return "客户端 IP 不在允许范围内。";
                case 13: return "远程桌面许可不可用。";
                case 14: return "远程桌面许可已过期。";
                case 15: return "用户名或密码错误。";
                default: return reason == 0 ? "远程桌面连接失败。" : "连接失败（错误码 " + reason + "）。";
            }
        }

        private static string FriendlyError(Exception ex)
        {
            string message = ex == null ? string.Empty : ex.Message;
            var com = ex as COMException;
            if (com != null)
                return "无法启动 Windows 远程桌面组件（0x" + com.HResult.ToString("X8") + "）。";
            if (message.IndexOf("mstscax", StringComparison.OrdinalIgnoreCase) >= 0)
                return "无法加载 Windows 远程桌面组件。";
            if (string.IsNullOrWhiteSpace(message))
                return "无法启动远程桌面会话。";
            if (message.Length > 120) message = message.Substring(0, 120) + "…";
            return message;
        }

        public void Stop()
        {
            bool hadSession = _view != null;
            Cleanup();
            State = TileState.Disconnected;
            if (!hadSession) LastError = string.Empty;
        }

        private void Cleanup()
        {
            if (_eventSink != null)
            {
                try { _eventSink.Dispose(); } catch { }
                _eventSink = null;
            }
            if (_ocx != null)
            {
                try { _ocx.Disconnect(); } catch { }
                try
                {
                    var nonScriptable = _ocx as IMsTscNonScriptable;
                    if (nonScriptable != null) nonScriptable.ResetPassword();
                }
                catch { }
            }
            if (_view != null)
            {
                try
                {
                    var parent = _view.Parent;
                    if (parent != null) parent.Controls.Remove(_view);
                    _view.Dispose();
                }
                catch { }
            }
            _ocx = null;
            _view = null;
        }

        /// <summary>
        /// 退出程序时的快速释放：不调用可能阻塞的 COM Disconnect，
        /// 只解除事件订阅并从父容器移除控件；进程退出由系统回收连接。
        /// 避免关闭窗口时逐个同步断开多个 RDP 会话导致卡死。
        /// </summary>
        public void DisposeFast()
        {
            try
            {
                if (_eventSink != null) { _eventSink.Dispose(); _eventSink = null; }
            }
            catch { }
            try
            {
                var v = _view;
                _view = null;
                _ocx = null;
                if (v != null)
                {
                    var parent = v.Parent;
                    if (parent != null) parent.Controls.Remove(v);
                }
            }
            catch { }
            State = TileState.Disconnected;
        }

        public void Dispose()
        {
            Cleanup();
            State = TileState.Disconnected;
            GC.SuppressFinalize(this);
        }
    }
}
