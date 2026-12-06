using System;
using System.Drawing;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class ConnectionDialog : DialogBase
    {
        private static readonly string[] ResolutionNames =
        {
            "1024 × 768", "1280 × 720", "1280 × 1024", "1366 × 768",
            "1440 × 900", "1600 × 900", "1920 × 1080", "1920 × 1200",
            "2560 × 1440", "3840 × 2160", "自定义"
        };
        private static readonly int[,] Resolutions =
        {
            { 1024, 768 }, { 1280, 720 }, { 1280, 1024 }, { 1366, 768 },
            { 1440, 900 }, { 1600, 900 }, { 1920, 1080 }, { 1920, 1200 },
            { 2560, 1440 }, { 3840, 2160 }
        };
        private static readonly string[] ColorNames = { "32 位（真彩色）", "24 位", "16 位" };
        private static readonly int[] ColorValues = { 32, 24, 16 };

        private readonly bool _editing;
        private readonly RdpProfile _original;
        private readonly InputBox _quickBox;
        private readonly FlatButton _quickFillButton;
        private readonly InputBox _nameBox;
        private readonly InputBox _hostBox;
        private readonly InputBox _portBox;
        private readonly InputBox _userBox;
        private readonly InputBox _passwordBox;
        private readonly Label _errorLabel;
        private readonly Label _passwordHint;
        private readonly SegmentedControl _mode;
        private readonly ChoiceBox _resolution;
        private readonly ChoiceBox _color;
        private readonly InputBox _widthBox;
        private readonly InputBox _heightBox;
        private readonly ModernCheckBox _showConnectionBar;
        private readonly ModernCheckBox _startFocused;
        private readonly Label _displaySummary;
        private readonly Label _resolutionLabel;
        private DisplayOptions _displayOptions;
        private bool _updatingDisplay;

        public ConnectionDialog(RdpProfile existing, string defaultAspectRatio = "16:9")
        {
            _editing = existing != null;
            _original = existing != null ? existing.Clone() : new RdpProfile();
            _displayOptions = existing != null ? DisplayOptions.FromProfile(existing) : new DisplayOptions();
            Text = _editing ? "编辑远程主机" : "添加远程主机";
            ClientSize = new Size(880, 660);
            ResizeRedraw = true;

            // 左侧：快速填入 + 连接参数
            AddLabel("快速填入", 28, 92, 70);
            _quickBox = MakeInput(28, 112, 282, "名称 IP地址 用户名 密码", false);
            _quickBox.MaxLength = 500;
            _quickBox.InnerTextBox.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    FillQuickEntry();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };
            _quickFillButton = new FlatButton
            {
                Text = "填入",
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(318, 114, 90, 36)
            };
            _quickFillButton.Click += delegate { FillQuickEntry(); };
            Controls.Add(_quickFillButton);

            _nameBox = MakeInput(28, 188, 380, "例如：财务-VM01", false);
            _hostBox = MakeInput(28, 268, 380, "例如：192.168.10.21 或 vm01.local", false);
            _portBox = MakeInput(28, 348, 110, "3389", false);
            _userBox = MakeInput(154, 348, 254, "例如：Administrator", false);
            _passwordBox = MakeInput(28, 428, 380, "留空则连接时手动输入", true);
            _passwordBox.ShowRevealButton = true;
            _passwordBox.PasswordMode = true;
            _passwordBox.MaxLength = 256;

            _nameBox.MaxLength = 60;
            _hostBox.MaxLength = 255;
            _portBox.MaxLength = 5;
            _userBox.MaxLength = 120;
            _portBox.InnerTextBox.KeyPress += delegate (object s, KeyPressEventArgs e)
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
            };

            AddLabel("名称", 28, 166);
            AddLabel("主机 / IP 地址", 28, 246);
            AddLabel("端口", 28, 326);
            AddLabel("用户名", 154, 326);
            AddLabel("密码", 28, 406);

            _passwordHint = new Label
            {
                Text = _editing && _original.PasswordUnavailable
                    ? "原密码无法解密，留空将保留原密码；输入新密码可覆盖。"
                    : "密码使用 Windows DPAPI 加密后保存在本机，不会以明文落盘。",
                ForeColor = Theme.TextFaint,
                BackColor = Theme.Bg,
                Font = Theme.Font(8f),
                AutoSize = false,
                Bounds = new Rectangle(48, 480, 360, 36)
            };
            Controls.Add(_passwordHint);
            var shield = new IconDrawSurface("shield", Theme.TextFaint, 15);
            shield.Bounds = new Rectangle(28, 482, 15, 15);
            Controls.Add(shield);

            _errorLabel = new Label
            {
                ForeColor = Theme.Danger,
                BackColor = Theme.Bg,
                Font = Theme.Font(8.3f),
                AutoSize = false,
                Bounds = new Rectangle(28, 522, 380, 40)
            };
            Controls.Add(_errorLabel);

            // 右侧：显示设置（内嵌，不再使用二级对话框）
            var displayTitle = new Label
            {
                Text = "显示设置",
                ForeColor = Theme.Text,
                BackColor = Theme.Bg,
                Font = Theme.Font(10f, FontStyle.Bold),
                AutoSize = false,
                Bounds = new Rectangle(448, 104, 220, 22)
            };
            Controls.Add(displayTitle);

            AddLabel("屏幕大小模式", 448, 132);
            _mode = new SegmentedControl { Bounds = new Rectangle(448, 154, 404, 34) };
            _mode.SetItems("动态分辨率", "拉伸", "滚动条");
            _mode.SelectedIndex = _displayOptions.Mode == "Scroll" ? 2 : (_displayOptions.Mode == "Dynamic" ? 0 : 1);
            Controls.Add(_mode);

            Controls.Add(new Label
            {
                Text = "动态分辨率：小窗口使用下方分辨率，放大后自动适配窗口；拉伸：固定分辨率拉伸铺满窗口；滚动条：保持原始大小。",
                ForeColor = Theme.TextFaint,
                BackColor = Theme.Bg,
                Font = Theme.Font(7.6f),
                AutoSize = false,
                Bounds = new Rectangle(448, 194, 404, 30)
            });

            _resolutionLabel = AddLabel("小窗口分辨率", 448, 234);
            _resolution = new ChoiceBox { Bounds = new Rectangle(448, 256, 404, 36) };
            _resolution.SetItems(ResolutionNames);
            Controls.Add(_resolution);

            AddLabel("自定义宽高", 448, 304, 90);
            _widthBox = new InputBox
            {
                Bounds = new Rectangle(548, 298, 90, 41),
                Placeholder = "宽度",
                MaxLength = 4
            };
            RestrictDigits(_widthBox);
            Controls.Add(_widthBox);
            Controls.Add(new Label
            {
                Text = "×",
                ForeColor = Theme.TextDim,
                BackColor = Theme.Bg,
                Font = Theme.Font(10f),
                AutoSize = false,
                Bounds = new Rectangle(643, 303, 18, 28),
                TextAlign = ContentAlignment.MiddleCenter
            });
            _heightBox = new InputBox
            {
                Bounds = new Rectangle(666, 298, 90, 41),
                Placeholder = "高度",
                MaxLength = 4
            };
            RestrictDigits(_heightBox);
            Controls.Add(_heightBox);
            Controls.Add(new Label
            {
                Text = "像素",
                ForeColor = Theme.TextFaint,
                BackColor = Theme.Bg,
                Font = Theme.Font(7.8f),
                AutoSize = false,
                Bounds = new Rectangle(762, 303, 34, 28)
            });

            AddLabel("颜色深度", 448, 354);
            _color = new ChoiceBox { Bounds = new Rectangle(448, 376, 220, 36) };
            _color.SetItems(ColorNames);
            _color.SelectedIndex = IndexOfColor(_displayOptions.ColorDepth);
            Controls.Add(_color);

            AddLabel("其他显示设置", 448, 424);
            _showConnectionBar = new ModernCheckBox
            {
                Text = "显示顶部连接栏",
                Checked = _displayOptions.ShowConnectionBar,
                Bounds = new Rectangle(448, 448, 220, 22)
            };
            Controls.Add(_showConnectionBar);
            _startFocused = new ModernCheckBox
            {
                Text = "启动时自动放大查看",
                Checked = _displayOptions.StartFocused,
                Bounds = new Rectangle(448, 476, 220, 22)
            };
            Controls.Add(_startFocused);

            _displaySummary = new Label
            {
                Text = string.Empty,
                ForeColor = Theme.TextDim,
                BackColor = Theme.Surface,
                Font = Theme.Font(8f),
                AutoSize = false,
                Bounds = new Rectangle(448, 510, 404, 28),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 8, 0)
            };
            Controls.Add(_displaySummary);

            var cancel = new FlatButton
            {
                Text = "取消",
                Variant = ButtonVariant.Ghost,
                Bounds = new Rectangle(554, 600, 70, 36)
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            var save = new FlatButton
            {
                Text = "保存",
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(634, 600, 84, 36)
            };
            save.Click += delegate { Commit(false); };
            Controls.Add(save);

            var saveConnect = new FlatButton
            {
                Text = "保存并连接",
                Variant = ButtonVariant.Primary,
                IconKind = "play",
                IconSize = 13,
                Bounds = new Rectangle(728, 600, 124, 36)
            };
            saveConnect.Click += delegate { Commit(true); };
            Controls.Add(saveConnect);

            _mode.SelectedIndexChanged += delegate
            {
                UpdateDisplayModeState();
                UpdateDisplaySummary();
            };
            _resolution.SelectedIndexChanged += delegate
            {
                if (!_widthBox.Enabled || _resolution.SelectedIndex >= Resolutions.GetLength(0))
                {
                    UpdateDisplayModeState();
                    UpdateDisplaySummary();
                    return;
                }
                int index = _resolution.SelectedIndex;
                if (index >= 0 && index < Resolutions.GetLength(0))
                {
                    _widthBox.Text = Resolutions[index, 0].ToString();
                    _heightBox.Text = Resolutions[index, 1].ToString();
                }
                UpdateDisplaySummary();
            };
            _color.SelectedIndexChanged += delegate { UpdateDisplaySummary(); };
            _showConnectionBar.CheckedChanged += delegate { UpdateDisplaySummary(); };
            _startFocused.CheckedChanged += delegate { UpdateDisplaySummary(); };
            _widthBox.TextChanged2 += delegate { OnDisplayValueEdited(); };
            _heightBox.TextChanged2 += delegate { OnDisplayValueEdited(); };

            SelectInitialResolution();
            UpdateDisplayModeState();
            UpdateDisplaySummary();

            if (_editing)
            {
                _nameBox.Text = _original.Name;
                _hostBox.Text = _original.Host;
                _portBox.Text = _original.Port.ToString();
                _userBox.Text = _original.Username;
                _passwordBox.Text = _original.Password;
            }
            else
            {
                _portBox.Text = "3389";
            }
        }

        public RdpProfile Result { get; private set; }
        public bool ConnectAfterSave { get; private set; }

        private InputBox MakeInput(int x, int y, int width, string placeholder, bool password)
        {
            var box = new InputBox
            {
                Bounds = new Rectangle(x, y, width, 42),
                Placeholder = placeholder,
                PasswordMode = password
            };
            Controls.Add(box);
            return box;
        }

        private static void RestrictDigits(InputBox box)
        {
            box.InnerTextBox.KeyPress += delegate (object s, KeyPressEventArgs e)
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
            };
        }

        private Label AddLabel(string text, int x, int y, int width = 180)
        {
            var label = new Label
            {
                Text = text,
                ForeColor = Theme.TextDim,
                BackColor = Theme.Bg,
                Font = Theme.Font(8.5f),
                AutoSize = false,
                Bounds = new Rectangle(x, y, width, 18)
            };
            Controls.Add(label);
            label.BringToFront();
            return label;
        }

        private static int IndexOfColor(int depth)
        {
            for (int i = 0; i < ColorValues.Length; i++)
                if (ColorValues[i] == depth) return i;
            return 0;
        }

        private void SelectInitialResolution()
        {
            int customIndex = ResolutionNames.Length - 1;
            int index = customIndex;
            for (int i = 0; i < Resolutions.GetLength(0); i++)
            {
                if (Resolutions[i, 0] == _displayOptions.Width && Resolutions[i, 1] == _displayOptions.Height)
                {
                    index = i;
                    break;
                }
            }
            _updatingDisplay = true;
            _resolution.SelectedIndex = index;
            _widthBox.Text = _displayOptions.Width.ToString();
            _heightBox.Text = _displayOptions.Height.ToString();
            _updatingDisplay = false;
        }

        private void UpdateDisplayModeState()
        {
            bool dynamic = _mode.SelectedIndex == 0;
            if (_resolutionLabel != null)
                _resolutionLabel.Text = dynamic ? "小窗口分辨率" : "远程桌面分辨率";
            // 动态分辨率模式也允许设置“小窗口分辨率”；放大查看时自动适配窗口。
            _resolution.Enabled = true;
            _widthBox.Enabled = true;
            _heightBox.Enabled = true;
            UpdateDisplaySummary();
        }

        private void OnDisplayValueEdited()
        {
            if (_updatingDisplay) return;

            int width;
            int height;
            if (int.TryParse(_widthBox.Text.Trim(), out width) &&
                int.TryParse(_heightBox.Text.Trim(), out height))
            {
                int customIndex = Resolutions.GetLength(0);
                bool matchesPreset = false;
                for (int i = 0; i < Resolutions.GetLength(0); i++)
                {
                    if (Resolutions[i, 0] == width && Resolutions[i, 1] == height)
                    {
                        matchesPreset = true;
                        break;
                    }
                }
                if (!matchesPreset && _resolution.SelectedIndex != customIndex)
                {
                    _updatingDisplay = true;
                    _resolution.SelectedIndex = customIndex;
                    _updatingDisplay = false;
                }
            }
            UpdateDisplaySummary();
        }

        private void UpdateDisplaySummary()
        {
            if (_displaySummary == null) return;
            int width;
            int height;
            bool hasSize = TryGetDisplaySize(out width, out height);
            int color = ColorValues[Math.Max(0, Math.Min(ColorValues.Length - 1, _color.SelectedIndex))];
            if (_mode.SelectedIndex == 0)
            {
                _displaySummary.Text = "动态分辨率 · 小窗口 " +
                    (hasSize ? width + "×" + height : "分辨率未设置") + " · " + color + " 位";
                return;
            }
            if (!hasSize)
            {
                _displaySummary.Text = "分辨率未设置";
                return;
            }
            string mode = _mode.SelectedIndex == 2 ? "滚动条" : "拉伸";
            _displaySummary.Text = mode + " · " + width + "×" + height + " · " + color + " 位" +
                (_showConnectionBar.Checked ? " · 显示连接栏" : "") +
                (_startFocused.Checked ? " · 启动时放大" : "");
        }

        private bool TryGetDisplaySize(out int width, out int height)
        {
            int index = _resolution.SelectedIndex;
            if (index >= 0 && index < Resolutions.GetLength(0))
            {
                width = Resolutions[index, 0];
                height = Resolutions[index, 1];
                return true;
            }
            width = 0;
            height = 0;
            int parsedWidth;
            int parsedHeight;
            if (!int.TryParse(_widthBox.Text.Trim(), out parsedWidth)) return false;
            if (!int.TryParse(_heightBox.Text.Trim(), out parsedHeight)) return false;
            width = parsedWidth;
            height = parsedHeight;
            return true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _nameBox.InnerTextBox.Focus();
            if (_editing) _nameBox.InnerTextBox.SelectAll();
            Native.ApplyDarkTitleBar(this);
        }

        protected override bool OnEnterKey()
        {
            if (_quickBox.ContainsFocus)
            {
                FillQuickEntry();
                return true;
            }
            if (_passwordBox.ContainsFocus || _hostBox.ContainsFocus || _nameBox.ContainsFocus ||
                _portBox.ContainsFocus || _userBox.ContainsFocus)
            {
                Commit(false);
                return true;
            }
            return false;
        }

        private void FillQuickEntry()
        {
            _errorLabel.ForeColor = Theme.Danger;
            string raw = _quickBox.Text.Trim();
            if (string.IsNullOrEmpty(raw))
            {
                _errorLabel.Text = "请粘贴或输入：名称 IP地址 用户名 密码";
                return;
            }

            string[] parts = raw.Replace('\t', ' ').Replace(',', ' ').Replace(';', ' ')
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                _errorLabel.Text = "格式错误，请使用：名称 IP地址 用户名 密码";
                return;
            }

            string name = parts[0];
            string host = parts[1];
            string user = parts.Length >= 3 ? parts[2] : string.Empty;
            string password = parts.Length >= 4 ? string.Join(" ", parts, 3, parts.Length - 3) : string.Empty;
            int port = 3389;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon)
            {
                int parsedPort;
                if (int.TryParse(host.Substring(colon + 1), out parsedPort))
                {
                    host = host.Substring(0, colon);
                    port = parsedPort;
                }
            }

            _nameBox.Text = name;
            _hostBox.Text = host;
            _portBox.Text = port.ToString();
            _userBox.Text = user;
            _passwordBox.Text = password;
            _quickBox.Text = string.Empty;
            _errorLabel.Text = "已自动填入，请检查后保存。";
            _errorLabel.ForeColor = Theme.TextFaint;
            _nameBox.InnerTextBox.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawDialogHeader(e.Graphics, Text, _editing ? "修改远程主机的连接参数" : "填写远程主机的连接信息", _editing ? "edit" : "monitor");
            using (var pen = new Pen(Theme.BorderSoft))
            {
                e.Graphics.DrawLine(pen, 0, 86, Width, 86);
                e.Graphics.DrawLine(pen, 428, 100, 428, 568);
                e.Graphics.DrawLine(pen, 0, 580, Width, 580);
            }
            using (var brush = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(brush, new Rectangle(448, 510, 404, 28));
            using (var pen = new Pen(Theme.BorderSoft))
                Theme.DrawRoundedBorder(e.Graphics, new Rectangle(448, 510, 404, 28), 7, Theme.BorderSoft);
        }

        private void Commit(bool connectAfter)
        {
            _errorLabel.Text = string.Empty;
            _errorLabel.ForeColor = Theme.Danger;
            _nameBox.HasError = false;
            _hostBox.HasError = false;
            _portBox.HasError = false;
            _widthBox.HasError = false;
            _heightBox.HasError = false;

            string name = _nameBox.Text.Trim();
            string host = CsvImport.NormalizeHost(_hostBox.Text);
            string portText = _portBox.Text.Trim();
            string username = _userBox.Text.Trim();
            string password = _passwordBox.Text;
            string error = null;

            int hostPortSeparator = host.LastIndexOf(':');
            if (hostPortSeparator > 0 && host.IndexOf(':') == hostPortSeparator && host.IndexOf(']') < 0)
            {
                int embeddedPort;
                if (int.TryParse(host.Substring(hostPortSeparator + 1), out embeddedPort))
                {
                    host = host.Substring(0, hostPortSeparator);
                    portText = embeddedPort.ToString();
                }
            }

            if (string.IsNullOrEmpty(name))
            {
                error = "请填写主机名称。";
                _nameBox.HasError = true;
            }
            else if (string.IsNullOrEmpty(host))
            {
                error = "请填写主机 IP 地址或主机名。";
                _hostBox.HasError = true;
            }
            else if (host.IndexOf(' ') >= 0 || host.IndexOf('/') >= 0)
            {
                error = "主机地址格式不正确，请勿包含空格或路径。";
                _hostBox.HasError = true;
            }

            int port = 3389;
            if (error == null && !string.IsNullOrEmpty(portText) && !int.TryParse(portText, out port))
            {
                error = "端口必须是数字。";
                _portBox.HasError = true;
            }
            else if (error == null && (port < 1 || port > 65535))
            {
                error = "端口必须在 1-65535 之间。";
                _portBox.HasError = true;
            }

            int displayWidth = _displayOptions.Width;
            int displayHeight = _displayOptions.Height;
            bool dynamic = _mode.SelectedIndex == 0;
            if (error == null)
            {
                if (!TryGetDisplaySize(out displayWidth, out displayHeight))
                {
                    error = "请选择或填写有效的分辨率。";
                    _widthBox.HasError = true;
                    _heightBox.HasError = true;
                }
                else if (displayWidth < 640 || displayWidth > 7680)
                {
                    error = "分辨率宽度必须在 640-7680 像素之间。";
                    _widthBox.HasError = true;
                }
                else if (displayHeight < 480 || displayHeight > 4320)
                {
                    error = "分辨率高度必须在 480-4320 像素之间。";
                    _heightBox.HasError = true;
                }
            }

            if (error != null)
            {
                _errorLabel.Text = error;
                return;
            }

            var result = new RdpProfile
            {
                Id = _editing ? _original.Id : Guid.NewGuid().ToString("N"),
                Name = name,
                Host = host,
                Port = port,
                Username = username,
                Password = password
            };

            if (_editing && string.IsNullOrEmpty(password) && _original.PasswordUnavailable)
            {
                result.Password = string.Empty;
                result.EncryptedPassword = _original.EncryptedPassword;
                result.PasswordUnavailable = true;
            }

            _displayOptions = new DisplayOptions
            {
                Mode = dynamic ? "Dynamic" : (_mode.SelectedIndex == 2 ? "Scroll" : "Fit"),
                Width = displayWidth,
                Height = displayHeight,
                ColorDepth = ColorValues[Math.Max(0, Math.Min(ColorValues.Length - 1, _color.SelectedIndex))],
                ShowConnectionBar = _showConnectionBar.Checked,
                StartFocused = _startFocused.Checked
            };
            _displayOptions.ApplyTo(result);

            Result = result;
            ConnectAfterSave = connectAfter;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    internal class IconDrawSurface : Control
    {
        private readonly string _kind;
        private readonly Color _color;
        private readonly int _size;

        public IconDrawSurface(string kind, Color color, int size)
        {
            _kind = kind;
            _color = color;
            _size = size;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Enabled = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Icons.Draw(e.Graphics, _kind, new Rectangle(0, 0, _size, _size), _color, 1.4f);
        }
    }
}
