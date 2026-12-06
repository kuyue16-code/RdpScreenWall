using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using Interlocked = System.Threading.Interlocked;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class RdpTile : Panel
    {
        public const int HeaderHeight = 40;

        private readonly Panel _body;
        private readonly TilePlaceholder _placeholder;
        private readonly Timer _timer;
        private readonly Timer _resizeTimer;
        private readonly Timer _restoreTimer;
        private readonly Timer _netTimer;
        private string _latencyText = string.Empty;
        private int _pingBusy;
        private RdpClientSession _session;
        private TileState _state;
        private string _lastError;
        private string _lastErrorDetail;
        private string _aspectRatio;
        private bool _selected;
        private bool _hover;
        private int _headerHover;
        private bool _shuttingDown;
        private bool _focusedView;
        private string _lastResolutionText;
        private Size _lastRegionSize;
        private ToolTip _toolTip;

        public RdpTile(RdpProfile profile, string aspectRatio)
        {
            Profile = profile;
            _aspectRatio = aspectRatio;
            _state = TileState.Disconnected;
            _lastError = string.Empty;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Surface;
            Margin = new Padding(0);
            MinimumSize = new Size(48, 70);

            _body = new Panel
            {
                BackColor = Color.FromArgb(8, 13, 19),
                TabStop = false
            };
            _placeholder = new TilePlaceholder(this);
            _body.Controls.Add(_placeholder);
            Controls.Add(_body);

            _timer = new Timer { Interval = 150 };
            _timer.Tick += TimerTick;

            _resizeTimer = new Timer { Interval = 350 };
            _resizeTimer.Tick += delegate
            {
                _resizeTimer.Stop();
                if (_session != null && _body != null)
                    _session.UpdateDisplaySize(_body.ClientSize.Width, _body.ClientSize.Height);
                string current = CurrentResolution;
                if (current != _lastResolutionText)
                {
                    _lastResolutionText = current;
                    Invalidate(new Rectangle(0, 0, Width, HeaderHeight));
                }
            };

            // 独立的还原定时器：反复进出放大时不会往 _resizeTimer 上叠加事件处理器。
            _restoreTimer = new Timer { Interval = 500 };
            _restoreTimer.Tick += OnRestoreTick;

            // 网络延迟：每 5 秒后台 Ping 一次主机，显示在标题栏。
            _netTimer = new Timer { Interval = 5000 };
            _netTimer.Tick += NetTimerTick;
            _netTimer.Start();

            MouseEnter += delegate { _hover = true; Invalidate(); };
            MouseLeave += delegate { _hover = false; _headerHover = 0; Invalidate(); };
            MouseMove += TileMouseMove;
            MouseDown += TileMouseDown;
            DoubleClick += delegate { RequestZoom(); };
            Click += delegate { OnSelectRequested(); };
        }

        public event EventHandler StateChanged;
        public event EventHandler SelectRequested;
        public event EventHandler ZoomRequested;
        public event EventHandler ErrorDetailsRequested;

        public RdpProfile Profile { get; private set; }

        public bool AcceptCertificateWarnings { get; set; } = true;

        public TileState State { get { return _state; } }

        public string LastError { get { return _lastError; } }
        public string LastErrorDetail { get { return _lastErrorDetail; } }

        public bool IsConnectedOrConnecting
        {
            get { return _state == TileState.Connected || _state == TileState.Connecting; }
        }

        public bool IsFocusedView { get { return _focusedView; } }

        /// <summary>当前远程桌面分辨率显示文本（如 1920×1080）。</summary>
        public string CurrentResolution
        {
            get
            {
                if (_session != null && _state == TileState.Connected)
                    return _session.CurrentResolution;
                return Profile.DisplayMode == "Dynamic" ? "动态" : Profile.DesktopWidth + "×" + Profile.DesktopHeight;
            }
        }

        public void SetFocusedView(bool focused)
        {
            _focusedView = focused;
            if (_session != null) _session.SetFocusedView(focused);
            // 放大时立即按新尺寸调整；返回屏幕墙时不在这里触发，
            // 由 RestoreResolutionAfterZoomOut 在画面缩小完成后再改分辨率。
            if (focused)
            {
                // 再次放大时取消还没触发的还原，避免之后把放大画面缩掉。
                if (_restoreTimer != null) _restoreTimer.Stop();
                NotifyLayoutChanged();
            }
        }

        /// <summary>
        /// 显式把画面区和远程控件（ActiveX 独立子窗口）设置到当前 tile 的尺寸并刷新。
        /// ActiveX 是独立子窗口，不会跟随 WinForms 的延迟布局自动撑开；
        /// 放大切换时必须在布局完成后手动设一次尺寸，否则会残留屏幕墙的小窗口尺寸。
        /// </summary>
        public void ForceLayoutToFocus()
        {
            if (_body != null)
            {
                _body.SetBounds(1, HeaderHeight,
                    Math.Max(0, Width - 2), Math.Max(0, Height - HeaderHeight - 1));
            }
            PerformLayout();
            if (_session != null && _session.View != null && _body != null)
            {
                try
                {
                    var v = _session.View;
                    v.Dock = DockStyle.Fill;
                    int w = Math.Max(1, _body.ClientSize.Width);
                    int h = Math.Max(1, _body.ClientSize.Height);
                    v.SetBounds(0, 0, w, h);
                    v.PerformLayout();
                    v.Invalidate();
                    v.Update();
                }
                catch { }
            }
            Invalidate();
        }

        /// <summary>
        /// 返回屏幕墙后，等画面缩小完成再按当前分辨率直接缩小填充小窗口。
        /// 不改远程分辨率，避免改分辨率导致的 SmartSizing 失效与翻转闪烁。
        /// </summary>
        public void RestoreResolutionAfterZoomOut()
        {
            if (_restoreTimer == null || _session == null || !_session.IsDynamicResolution) return;
            _restoreTimer.Stop();
            _restoreTimer.Start();
        }

        private void OnRestoreTick(object sender, EventArgs e)
        {
            _restoreTimer.Stop();
            if (_session != null && !_focusedView)
                _session.ShrinkToFit();
        }

        public bool RemoteHasFocus
        {
            get
            {
                if (_session == null || _session.View == null) return false;
                return _session.View.Focused || _session.View.ContainsFocus;
            }
        }

        public bool ContainsRemoteWindow(IntPtr hwnd)
        {
            if (_session == null || _session.View == null || !_session.View.IsHandleCreated) return false;
            if (hwnd == _session.View.Handle) return true;
            return Native.IsChild(_session.View.Handle, hwnd);
        }

        public bool Selected
        {
            get { return _selected; }
            set { if (_selected != value) { _selected = value; Invalidate(); } }
        }

        public ToolTip SharedToolTip
        {
            get { return _toolTip; }
            set
            {
                _toolTip = value;
                if (_toolTip != null) _toolTip.SetToolTip(_body, "双击放大查看");
            }
        }

        public void SetAspectRatio(string ratio)
        {
            if (!string.IsNullOrEmpty(ratio)) _aspectRatio = ratio;
        }

        public void RefreshProfile(RdpProfile profile)
        {
            Profile = profile;
            Invalidate();
            _placeholder.Invalidate();
        }

        public void SetContextMenu(ContextMenuStrip menu)
        {
            ContextMenuStrip = menu;
            _body.ContextMenuStrip = menu;
            _placeholder.ContextMenuStrip = menu;
        }

        public void Connect()
        {
            if (_shuttingDown) return;
            if (_state == TileState.Connecting || _state == TileState.Connected) return;

            if (!RdpAxHost.IsAvailable)
            {
                SetState(TileState.Error, "当前系统未安装远程桌面 ActiveX 组件。");
                return;
            }

            _lastError = string.Empty;
            _lastErrorDetail = string.Empty;
            SetState(TileState.Connecting, string.Empty);
            _session = new RdpClientSession();
            _session.ResolutionChanged += delegate
            {
                string current = CurrentResolution;
                if (current != _lastResolutionText)
                {
                    _lastResolutionText = current;
                    Invalidate(new Rectangle(0, 0, Width, HeaderHeight));
                }
            };
            _session.Start(Profile, _body, _aspectRatio, AcceptCertificateWarnings, _focusedView);
            _body.Controls.SetChildIndex(_placeholder, 0);
            _placeholder.Visible = true;
            _placeholder.BringToFront();

            if (_session.State == TileState.Error)
            {
                _lastError = _session.LastError;
                _lastErrorDetail = _session.LastErrorDetail;
                _session.Dispose();
                _session = null;
                SetState(TileState.Error, _lastError);
                return;
            }

            _timer.Interval = 150;
            _timer.Start();
            _placeholder.Invalidate();
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
        }

        public void Disconnect()
        {
            if (_session != null)
            {
                SetState(TileState.Disconnecting, string.Empty);
                try { _session.Stop(); }
                catch (Exception ex) { AppLog.Error("断开远程会话失败", ex); }
                try { _session.Dispose(); }
                catch { }
                _session = null;
            }
            _timer.Stop();
            _resizeTimer.Stop();
            _restoreTimer.Stop();
            _lastErrorDetail = string.Empty;
            SetState(TileState.Disconnected, string.Empty);
            _placeholder.Visible = true;
            _placeholder.Invalidate();
        }

        public void Shutdown()
        {
            _shuttingDown = true;
            _timer.Stop();
            _resizeTimer.Stop();
            _restoreTimer.Stop();
            _netTimer.Stop();
            if (_session != null)
            {
                try { _session.Dispose(); } catch { }
                _session = null;
            }
        }

        /// <summary>退出程序时的快速关闭：不等待 COM 断开，避免关闭窗口卡死。</summary>
        public void ShutdownFast()
        {
            _shuttingDown = true;
            try { _timer.Stop(); } catch { }
            try { _resizeTimer.Stop(); } catch { }
            try { _restoreTimer.Stop(); } catch { }
            try { _netTimer.Stop(); } catch { }
            if (_session != null)
            {
                try { _session.DisposeFast(); } catch { }
                _session = null;
            }
        }

        private async void NetTimerTick(object sender, EventArgs e)
        {
            if (_shuttingDown) return;
            if (Interlocked.Exchange(ref _pingBusy, 1) == 1) return;
            string host = Profile == null ? null : Profile.Host;
            if (string.IsNullOrEmpty(host))
            {
                Interlocked.Exchange(ref _pingBusy, 0);
                return;
            }
            string text = "—";
            try
            {
                int port = Profile == null ? 3389 : Profile.Port;
                // 先尝试 ICMP Ping；被防火墙拦截时退回 TCP 连接 RDP 端口测速。
                bool got = false;
                try
                {
                    using (var ping = new Ping())
                    {
                        PingReply reply = await ping.SendPingAsync(host, 1200).ConfigureAwait(false);
                        if (reply != null && reply.Status == IPStatus.Success)
                        {
                            text = reply.RoundtripTime + "ms";
                            got = true;
                        }
                    }
                }
                catch { }

                if (!got)
                {
                    var sw = Stopwatch.StartNew();
                    using (var client = new TcpClient())
                    {
                        Task connect = client.ConnectAsync(host, port <= 0 ? 3389 : port);
                        Task done = await Task.WhenAny(connect, Task.Delay(1500)).ConfigureAwait(false);
                        if (ReferenceEquals(done, connect) && client.Connected)
                        {
                            sw.Stop();
                            text = sw.ElapsedMilliseconds + "ms";
                        }
                    }
                }
            }
            catch
            {
                text = "—";
            }
            finally
            {
                Interlocked.Exchange(ref _pingBusy, 0);
            }
            SetLatencySafe(text);
        }

        private void SetLatencySafe(string text)
        {
            if (_shuttingDown || IsDisposed) return;
            try
            {
                if (IsHandleCreated && InvokeRequired)
                    BeginInvoke(new Action(delegate { SetLatency(text); }));
                else
                    SetLatency(text);
            }
            catch { }
        }

        private void SetLatency(string text)
        {
            if (_latencyText == text) return;
            _latencyText = text;
            Invalidate(new Rectangle(0, 0, Width, HeaderHeight));
        }

        private void TimerTick(object sender, EventArgs e)
        {
            if (_session == null) { _timer.Stop(); return; }
            try
            {
                if (_session.Poll())
                {
                    if (_session.State == TileState.Connected)
                    {
                        _timer.Interval = 800;
                        _placeholder.Visible = false;
                        if (_session.View != null)
                        {
                            _session.View.Visible = true;
                            _session.View.BringToFront();
                            _session.View.Invalidate();
                        }
                        _session.UpdateDisplaySize(_body.ClientSize.Width, _body.ClientSize.Height);
                        // 若连接建立时正处于放大查看，显式按放大区域尺寸撑开画面。
                        if (_focusedView) ForceLayoutToFocus();
                        SetState(TileState.Connected, string.Empty);
                        if (StateChanged != null) StateChanged(this, EventArgs.Empty);
                    }
                    else if (_session.State == TileState.Error)
                    {
                        _lastError = _session.LastError;
                        _lastErrorDetail = _session.LastErrorDetail;
                        _timer.Stop();
                        _placeholder.Visible = true;
                        _placeholder.BringToFront();
                        SetState(TileState.Error, _lastError);
                        if (_session.View == null)
                        {
                            try { _session.Dispose(); } catch { }
                            _session = null;
                        }
                        if (StateChanged != null) StateChanged(this, EventArgs.Empty);
                    }
                }
                else if (_state == TileState.Connecting)
                {
                    _placeholder.Invalidate();
                }

                // 已连接时持续驱动一次：连接初期远程会话尚未就绪时按间隔重试动态分辨率。
                if (_state == TileState.Connected)
                    _session.UpdateDisplaySize(_body.ClientSize.Width, _body.ClientSize.Height);

                // 分辨率变化后刷新标题栏显示。
                string current = CurrentResolution;
                if (current != _lastResolutionText)
                {
                    _lastResolutionText = current;
                    Invalidate(new Rectangle(0, 0, Width, HeaderHeight));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("轮询远程会话状态失败", ex);
                _lastError = "远程会话状态异常。";
                _lastErrorDetail = ex.ToString();
                _timer.Stop();
                if (_session != null) { try { _session.Dispose(); } catch { } _session = null; }
                _placeholder.Visible = true;
                SetState(TileState.Error, _lastError);
                if (StateChanged != null) StateChanged(this, EventArgs.Empty);
            }
        }

        private void SetState(TileState state, string error)
        {
            _state = state;
            _lastError = error ?? string.Empty;
            Invalidate();
            _placeholder.Invalidate();
        }

        private Rectangle PowerRect
        {
            get
            {
                if (Width < 130) return Rectangle.Empty;
                return new Rectangle(Width - 66, 7, 26, 26);
            }
        }

        private Rectangle MoreRect
        {
            get
            {
                if (Width < 168) return Rectangle.Empty;
                return new Rectangle(Width - 36, 7, 26, 26);
            }
        }

        private void TileMouseMove(object sender, MouseEventArgs e)
        {
            int hover = 0;
            if (PowerRect.Contains(e.Location)) hover = 1;
            else if (MoreRect.Contains(e.Location)) hover = 2;
            if (hover != _headerHover)
            {
                _headerHover = hover;
                Invalidate(new Rectangle(Width - 80, 0, 80, HeaderHeight));
            }
            Cursor = hover > 0 ? Cursors.Hand : Cursors.Default;
        }

        private void TileMouseDown(object sender, MouseEventArgs e)
        {
            OnSelectRequested();
            if (e.Button != MouseButtons.Left) return;
            if (PowerRect.Contains(e.Location))
            {
                if (_state == TileState.Connected || _state == TileState.Connecting) Disconnect();
                else Connect();
                return;
            }
            if (MoreRect.Contains(e.Location))
            {
                if (ContextMenuStrip != null)
                    ContextMenuStrip.Show(this, new Point(e.X, e.Y));
                return;
            }
        }

        public void RequestSelect()
        {
            OnSelectRequested();
        }

        public void RequestZoom()
        {
            if (ZoomRequested != null) ZoomRequested(this, EventArgs.Empty);
        }

        public void RequestErrorDetails()
        {
            if (ErrorDetailsRequested != null) ErrorDetailsRequested(this, EventArgs.Empty);
        }

        public void NotifyLayoutChanged()
        {
            if (_resizeTimer != null && _session != null && _session.IsDynamicResolution)
            {
                _resizeTimer.Stop();
                _resizeTimer.Start();
            }
        }

        private void OnSelectRequested()
        {
            if (SelectRequested != null) SelectRequested(this, EventArgs.Empty);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Size newSize = new Size(Width, Height);
            // 尺寸未真正变化时跳过 Region 重建和布局通知，避免返回屏幕墙时
            // 同一尺寸被多次设置导致控件反复重绘（闪烁）。
            if (newSize == _lastRegionSize) return;
            _lastRegionSize = newSize;

            if (_body != null)
                _body.SetBounds(1, HeaderHeight, Math.Max(0, Width - 2), Math.Max(0, Height - HeaderHeight - 1));
            using (var path = Theme.RoundedRect(new Rectangle(0, 0, Width, Height), 10))
            {
                var oldRegion = Region;
                Region = new Region(path);
                if (oldRegion != null) oldRegion.Dispose();
            }
            if (_resizeTimer != null && _session != null && _session.IsDynamicResolution)
            {
                _resizeTimer.Stop();
                _resizeTimer.Start();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color fill = _hover ? Color.FromArgb(18, 25, 34) : Theme.Surface;
            Theme.FillRounded(g, new Rectangle(0, 0, Width, Height), 10, fill);

            Color border = Theme.BorderSoft;
            if (_selected) border = Theme.AccentDark;
            else if (_state == TileState.Connected) border = Color.FromArgb(40, 94, 79);
            else if (_state == TileState.Error) border = Color.FromArgb(95, 45, 51);
            else if (_hover) border = Theme.Border;
            Theme.DrawRoundedBorder(g, new Rectangle(0, 0, Width, Height), 10, border, _selected ? 1.5f : 1f);

            Color dot = StateColor(_state);
            if (_state == TileState.Connected)
            {
                using (var glow = new SolidBrush(Color.FromArgb(45, dot)))
                    g.FillEllipse(glow, 9, 15, 16, 16);
            }
            using (var brush = new SolidBrush(dot))
                g.FillEllipse(brush, 13, 19, 8, 8);

            int textLeft = 26;
            int rightReserve = MoreRect.Contains(new Point(Width - 36, 20)) ? 78 : (PowerRect.IsEmpty ? 10 : 36);
            int textWidth = Math.Max(8, Width - textLeft - rightReserve);
            TextRenderer.DrawText(g, Theme.Ellipsize(g, Profile.DisplayName, Theme.Font(9.25f, FontStyle.Bold), textWidth),
                Theme.Font(9.25f, FontStyle.Bold), new Rectangle(textLeft, 6, textWidth, 18), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (Width >= 118)
            {
                string subtitle = Profile.Endpoint;
                string resolution = CurrentResolution;
                if (!string.IsNullOrEmpty(resolution) && Width >= 200)
                    subtitle += "  ·  " + resolution;
                if (!string.IsNullOrEmpty(_latencyText) && Width >= 200)
                    subtitle += "  ·  " + _latencyText;
                TextRenderer.DrawText(g, Theme.Ellipsize(g, subtitle, Theme.Font(7.8f), textWidth),
                    Theme.Font(7.8f), new Rectangle(textLeft, 22, textWidth, 14), Theme.TextFaint,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }

            DrawHeaderButton(g, PowerRect, _state == TileState.Connected || _state == TileState.Connecting ? "stop" : "power", 1);
            DrawHeaderButton(g, MoreRect, "more", 2);
        }

        private void DrawHeaderButton(Graphics g, Rectangle rect, string icon, int index)
        {
            if (rect.IsEmpty) return;
            if (_headerHover == index)
                Theme.FillRounded(g, rect, 6, Theme.Surface2);
            Color c = _headerHover == index ? Theme.Text : Theme.TextFaint;
            if (index == 1 && _state == TileState.Connected) c = Theme.Success;
            if (index == 1 && _state == TileState.Error) c = Theme.Danger;
            Icons.Draw(g, icon, new Rectangle(rect.X + 6, rect.Y + 6, 14, 14), c, 1.55f);
        }

        public static Color StateColor(TileState state)
        {
            switch (state)
            {
                case TileState.Connected: return Theme.Success;
                case TileState.Connecting: return Theme.Warning;
                case TileState.Error: return Theme.Danger;
                case TileState.Disconnecting: return Theme.Warning;
                default: return Color.FromArgb(100, 116, 139);
            }
        }

        private class TilePlaceholder : Control
        {
            private readonly RdpTile _owner;
            private bool _hover;
            private bool _detailsHover;

            public TilePlaceholder(RdpTile owner)
            {
                _owner = owner;
                Dock = DockStyle.Fill;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                         ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.FromArgb(8, 13, 19);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.Selectable, false);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                _hover = true;
                Invalidate();
                base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                _hover = false;
                _detailsHover = false;
                Cursor = Cursors.Hand;
                Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                bool hover = _owner._state == TileState.Error && !DetailsButtonRect().IsEmpty &&
                             DetailsButtonRect().Contains(e.Location);
                if (hover != _detailsHover)
                {
                    _detailsHover = hover;
                    Invalidate();
                }
                Cursor = Cursors.Hand;
                base.OnMouseMove(e);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    _owner.RequestSelect();
                    if (_owner._state == TileState.Error && !DetailsButtonRect().IsEmpty &&
                        DetailsButtonRect().Contains(e.Location))
                    {
                        _owner.RequestErrorDetails();
                        return;
                    }
                    _owner.Connect();
                }
                base.OnMouseDown(e);
            }

            protected override void OnDoubleClick(EventArgs e)
            {
                _owner.RequestZoom();
                base.OnDoubleClick(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                var bounds = new Rectangle(0, 0, Width, Height);
                using (var brush = new SolidBrush(Color.FromArgb(8, 13, 19)))
                    g.FillRectangle(brush, bounds);
                Theme.DrawDotGrid(g, bounds, 22, Color.FromArgb(17, 24, 33));

                bool large = Width >= 440 && Height >= 240;
                bool compact = Width < 150 || Height < 105;
                int centerX = Width / 2;
                int centerY = Height / 2;

                if (_owner._state == TileState.Connecting)
                {
                    int spinner = large ? 34 : 22;
                    int spinnerY = large ? centerY - 44 : (compact ? centerY - 13 : centerY - 26);
                    DrawSpinner(g, centerX, spinnerY, spinner, Theme.Warning);
                    DrawCentered(g, "正在连接…", Theme.Font(large ? 11.5f : (compact ? 8f : 9f), FontStyle.Bold), Theme.TextDim,
                        large ? centerY + 2 : (compact ? centerY + 2 : centerY), Width - 12);
                    if (!compact)
                        DrawCentered(g, _owner.Profile.Endpoint, Theme.Font(large ? 9f : 7.8f), Theme.TextFaint,
                            large ? centerY + 30 : centerY + 22, Width - 16);
                }
                else if (_owner._state == TileState.Error || _owner._state == TileState.Disconnecting)
                {
                    bool error = _owner._state == TileState.Error;
                    int iconSize = compact ? 18 : (large ? 44 : 28);
                    int iconY = large ? centerY - 82 : (compact ? centerY - 22 : centerY - 42);
                    Icons.Draw(g, error ? "warning" : "refresh", new Rectangle(centerX - iconSize / 2, iconY, iconSize, iconSize),
                        error ? Theme.Danger : Theme.Warning, 1.6f);
                    DrawCentered(g, error ? "连接失败" : "正在断开…", Theme.Font(large ? 11.5f : (compact ? 8f : 9.2f), FontStyle.Bold),
                        error ? Theme.Danger : Theme.TextDim, large ? centerY - 18 : (compact ? centerY + 1 : centerY - 2), Width - 10);
                    if (!compact)
                    {
                        string detail = string.IsNullOrEmpty(_owner._lastError) ? "点击重新连接" : _owner._lastError;
                        var button = DetailsButtonRect();
                        int detailTop = large ? centerY + 18 : centerY + 20;
                        int detailHeight = Math.Max(16, button.Top - detailTop - 4);
                        var detailRect = new Rectangle(large ? 30 : 12, detailTop, Width - (large ? 60 : 24), detailHeight);
                        TextRenderer.DrawText(g, detail, Theme.Font(large ? 8.8f : 7.6f), detailRect, Theme.TextFaint,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                        if (error)
                        {
                            Color fill = _detailsHover ? Theme.Danger : Theme.DangerSoft;
                            Theme.FillRounded(g, button, 7, fill);
                            Theme.DrawRoundedBorder(g, button, 7, Color.FromArgb(110, Theme.Danger));
                            TextRenderer.DrawText(g, "查看详情", Theme.Font(large ? 9f : 8f, FontStyle.Bold), button,
                                _detailsHover ? Color.White : Theme.Danger,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        }
                    }
                }
                else
                {
                    int iconSize = compact ? 20 : (large ? 52 : 34);
                    int iconY = large ? centerY - 100 : (compact ? centerY - 22 : centerY - 46);
                    if (iconSize > 0)
                        Icons.Draw(g, "monitor", new Rectangle(centerX - iconSize / 2, iconY, iconSize, iconSize),
                            _hover ? Theme.Accent : Color.FromArgb(80, 96, 113), 1.5f);
                    DrawCentered(g, "未连接", Theme.Font(large ? 12f : (compact ? 8f : 9.2f), FontStyle.Bold),
                        _hover ? Theme.Text : Theme.TextDim, large ? centerY - 18 : (compact ? centerY + 3 : centerY - 4), Width - 10);
                    if (!compact)
                    {
                        DrawCentered(g, _owner.Profile.Endpoint, Theme.Font(large ? 9.2f : 7.8f), Theme.TextFaint,
                            large ? centerY + 12 : centerY + 20, Width - 18);
                        var button = ConnectButtonRect(large);
                        Color fill = _hover ? Theme.Accent : Theme.AccentSoft;
                        Color text = _hover ? Color.FromArgb(4, 18, 23) : Theme.Accent;
                        Theme.FillRounded(g, button, 8, fill);
                        if (!_hover) Theme.DrawRoundedBorder(g, button, 8, Color.FromArgb(45, 110, 126));
                        TextRenderer.DrawText(g, "连接", Theme.Font(large ? 9.5f : 8.2f, FontStyle.Bold), button, text,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                }
            }

            private Rectangle ConnectButtonRect(bool large)
            {
                if (large)
                {
                    int w = 108;
                    return new Rectangle((Width - w) / 2, Height / 2 + 48, w, 30);
                }
                int width = Math.Min(92, Math.Max(54, Width / 3));
                return new Rectangle((Width - width) / 2, Height - 34, width, 23);
            }

            private Rectangle DetailsButtonRect()
            {
                if (Width < 150 || Height < 105) return Rectangle.Empty;
                bool large = Width >= 440 && Height >= 240;
                int w = large ? 112 : 82;
                int h = large ? 30 : 23;
                int y = large ? Height / 2 + 90 : Height - 30;
                return new Rectangle((Width - w) / 2, y, w, h);
            }

            private void DrawCentered(Graphics g, string text, Font font, Color color, int centerY, int maxWidth)
            {
                Size size = TextRenderer.MeasureText(text, font);
                int width = Math.Min(maxWidth, Math.Max(2, size.Width + 4));
                var rect = new Rectangle((Width - width) / 2, centerY - size.Height / 2, width, size.Height);
                TextRenderer.DrawText(g, Theme.Ellipsize(g, text, font, width), font, rect, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            private static void DrawSpinner(Graphics g, int centerX, int centerY, int size, Color color)
            {
                var rect = new Rectangle(centerX - size / 2, centerY - size / 2, size, size);
                int angle = (Environment.TickCount / 5) % 360;
                using (var pen = new Pen(color, 2.2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, rect, angle, 255);
                }
            }
        }
    }
}
