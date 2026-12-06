using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class MainForm : Form, IMessageFilter
    {
        private readonly AppData _data;
        private readonly bool _demoMode;
        private readonly List<RdpTile> _tiles = new List<RdpTile>();
        private RdpTile _selected;
        private bool _suppressSelection;
        private bool _closing;
        private bool _focusMode;
        private RdpTile _focusedTile;
        private Control _focusOriginalParent;
        private int _focusOriginalIndex;
        private Padding _focusOriginalMargin;

        private BufferedPanel _sidebar;
        private BufferedPanel _right;
        private Panel _sidebarSplitter;
        private Panel _sidebarRestore;
        private bool _draggingSidebar;
        private WallToolbar _toolbar;
        private WallFlowPanel _wall;
        private EmptyWallView _emptyView;
        private BufferedPanel _focusOverlay;
        private FocusHeaderBar _focusBar;
        private BufferedPanel _focusTileHost;
        private HostListBox _hostList;
        private SearchBox _search;
        private SectionHeader _sectionHeader;
        private StatusBarView _statusBar;
        private NumberStepper _columns;
        private SegmentedControl _ratio;
        private FlatButton _connectAllButton;
        private FlatButton _disconnectAllButton;
        private IconButton _settingsButton;
        private Label _columnsLabel;
        private Label _ratioLabel;
        private ToolTip _toolTip;
        private ContextMenuStrip _tileMenu;
        private ToolStripMenuItem _menuConnect;
        private ToolStripMenuItem _menuDisconnect;
        private ToolStripMenuItem _menuZoom;
        private ToolStripMenuItem _menuErrorDetails;
        private ToolStripMenuItem _menuEdit;
        private ToolStripMenuItem _menuCopy;
        private ToolStripMenuItem _menuDelete;
        private Timer _connectTimer;
        private Timer _searchTimer;
        private Timer _startupTimer;
        private Queue<RdpTile> _connectQueue;
        private int _connectBatchTotal;
        private int _connectBatchIndex;

        public MainForm(AppData data, bool demoMode)
        {
            _data = data ?? new AppData();
            _demoMode = demoMode;
            if (_data.Profiles == null) _data.Profiles = new List<RdpProfile>();
            if (_data.Settings == null) _data.Settings = new AppSettings();
            _data.Settings.Normalize();
            ApplyConnectionOptions();

            Text = demoMode ? "RDP 屏幕墙  ·  演示模式" : "RDP 屏幕墙";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Font(9f);
            MinimumSize = new Size(1180, 720);
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
            LoadProfiles();
            RestoreWindowBounds();
            UpdateSummary();
            UpdateStatus("就绪", Theme.Success);

            _searchTimer = new Timer { Interval = 180 };
            _searchTimer.Tick += delegate { _searchTimer.Stop(); RebuildHostList(); };
            _search.SearchTextChanged += delegate
            {
                _searchTimer.Stop();
                _searchTimer.Start();
            };

            _connectTimer = new Timer { Interval = 180 };
            _connectTimer.Tick += ConnectQueueTick;

            _startupTimer = new Timer { Interval = 900 };
            _startupTimer.Tick += delegate
            {
                _startupTimer.Stop();
                if (_data.Settings.AutoConnectOnStartup && _tiles.Count > 0) ConnectAll();
            };
            _startupTimer.Start();
            Application.AddMessageFilter(this);
            Application.ApplicationExit += delegate
            {
                try { DataStore.Save(_data); }
                catch (Exception ex) { AppLog.Error("应用退出时保存配置失败", ex); }
            };
        }

        public bool PreFilterMessage(ref Message m)
        {
            // 屏幕墙模式下，双击已连接的远程桌面画面直接放大；
            // 放大后不再拦截，鼠标键盘完整交给远程主机。
            const int WM_LBUTTONDBLCLK = 0x0203;
            if (m.Msg != WM_LBUTTONDBLCLK || _focusMode || _closing) return false;
            foreach (var tile in _tiles)
            {
                if (!tile.ContainsRemoteWindow(m.HWnd)) continue;
                if (IsHandleCreated)
                {
                    var target = tile;
                    BeginInvoke(new Action(delegate { EnterFocus(target); }));
                }
                return true;
            }
            return false;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.ApplyDarkTitleBar(this);
            Native.ApplyDarkScrollbars(_wall);
            Native.ApplyDarkScrollbars(_hostList);
            if (_data.Settings.WindowMaximized) WindowState = FormWindowState.Maximized;
        }

        private void BuildUi()
        {
            _sidebar = new BufferedPanel { BackColor = Theme.Sidebar };
            _right = new BufferedPanel { BackColor = Theme.Bg };
            Controls.Add(_sidebar);
            Controls.Add(_right);

            _sidebarSplitter = new Panel { BackColor = Theme.BorderSoft, Cursor = Cursors.SizeWE, Width = 4 };
            _sidebarSplitter.MouseEnter += delegate { _sidebarSplitter.BackColor = Theme.Border; };
            _sidebarSplitter.MouseLeave += delegate { _sidebarSplitter.BackColor = Theme.BorderSoft; };
            _sidebarSplitter.MouseDown += delegate (object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                _draggingSidebar = true;
                _sidebarSplitter.Capture = true;
            };
            _sidebarSplitter.MouseMove += delegate
            {
                if (!_draggingSidebar) return;
                int width = Math.Max(200, Math.Min(600, PointToClient(Cursor.Position).X - 2));
                if (width == _data.Settings.SidebarWidth) return;
                _data.Settings.SidebarWidth = width;
                LayoutShell();
            };
            _sidebarSplitter.MouseUp += delegate (object sender, MouseEventArgs e)
            {
                if (!_draggingSidebar) return;
                _draggingSidebar = false;
                _sidebarSplitter.Capture = false;
                SaveData();
            };
            Controls.Add(_sidebarSplitter);

            _sidebarRestore = new Panel { BackColor = Theme.BorderSoft, Cursor = Cursors.Hand, Width = 6, Visible = false };
            _sidebarRestore.MouseEnter += delegate { _sidebarRestore.BackColor = Theme.AccentDark; };
            _sidebarRestore.MouseLeave += delegate { _sidebarRestore.BackColor = Theme.BorderSoft; };
            _sidebarRestore.Click += delegate { SetSidebarHidden(false); };
            Controls.Add(_sidebarRestore);

            _statusBar = new StatusBarView();
            Controls.Add(_statusBar);

            var sidebarBorder = new Panel { BackColor = Theme.BorderSoft, Width = 1 };
            _sidebar.Controls.Add(sidebarBorder);
            sidebarBorder.Name = "sidebarBorder";

            var brand = new BrandHeader();
            _sidebar.Controls.Add(brand);
            brand.Name = "brand";

            _search = new SearchBox();
            _sidebar.Controls.Add(_search);
            _search.Name = "search";

            _sectionHeader = new SectionHeader();
            _sidebar.Controls.Add(_sectionHeader);
            _sectionHeader.Name = "section";

            _hostList = new HostListBox();
            _hostList.StateProvider = GetTileState;
            _hostList.SelectedIndexChanged += HostListSelectionChanged;
            _hostList.MouseClick += HostListMouseClick;
            _hostList.MouseDown += HostListMouseDown;
            _sidebar.Controls.Add(_hostList);
            _hostList.Name = "hostList";

            var footer = new BufferedPanel { BackColor = Theme.Sidebar };
            _sidebar.Controls.Add(footer);
            footer.Name = "footer";

            var addButton = new FlatButton
            {
                Text = "单个添加",
                IconKind = "plus",
                IconSize = 14,
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(16, 12, 122, 36)
            };
            addButton.Click += delegate { ShowAddDialog(); };
            addButton.Name = "addButton";
            footer.Controls.Add(addButton);

            var bulkButton = new FlatButton
            {
                Text = "批量导入",
                IconKind = "upload",
                IconSize = 14,
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(148, 12, 128, 36)
            };
            bulkButton.Click += delegate { ShowBulkDialog(); };
            bulkButton.Name = "bulkButton";
            footer.Controls.Add(bulkButton);

            var dataLink = new FlatButton
            {
                Text = "打开配置目录",
                IconKind = "folder",
                IconSize = 12,
                Variant = ButtonVariant.Ghost,
                Bounds = new Rectangle(10, 54, 150, 28),
                Font = Theme.Font(8f)
            };
            dataLink.Click += delegate { OpenDataFolder(); };
            dataLink.Name = "dataLink";
            footer.Controls.Add(dataLink);

            var version = new Label
            {
                Text = AppInfo.DisplayVersion,
                ForeColor = Color.FromArgb(72, 86, 101),
                BackColor = Color.Transparent,
                Font = Theme.Font(7.2f),
                AutoSize = false,
                Bounds = new Rectangle(220, 57, 56, 18),
                TextAlign = ContentAlignment.TopRight
            };
            footer.Controls.Add(version);
            version.Name = "version";

            var hideSidebarButton = new IconButton
            {
                IconKind = "chevron-left",
                IconSize = 14,
                HoverFill = Theme.Surface2,
                ShowBorder = true,
                CornerRadius = 7,
                Bounds = new Rectangle(248, 52, 32, 28)
            };
            hideSidebarButton.Name = "hideSidebar";
            hideSidebarButton.Click += delegate { SetSidebarHidden(true); };
            footer.Controls.Add(hideSidebarButton);

            _toolbar = new WallToolbar();
            _right.Controls.Add(_toolbar);

            _columnsLabel = MakeToolbarLabel("每行");
            _ratioLabel = MakeToolbarLabel("窗口比例");
            _toolbar.Controls.Add(_columnsLabel);
            _toolbar.Controls.Add(_ratioLabel);

            _columns = new NumberStepper
            {
                Minimum = 1,
                Maximum = 20,
                Value = _data.Settings.Columns
            };
            _columns.ValueChanged += delegate
            {
                _data.Settings.Columns = _columns.Value;
                ApplyTileSizes();
                SaveData();
            };
            _toolbar.Controls.Add(_columns);

            _ratio = new SegmentedControl();
            _ratio.SetItems("16:9", "4:3");
            _ratio.SelectedIndex = _data.Settings.AspectRatio == "4:3" ? 1 : 0;
            _ratio.SelectedIndexChanged += delegate
            {
                _data.Settings.AspectRatio = _ratio.SelectedItem;
                foreach (var tile in _tiles) tile.SetAspectRatio(_data.Settings.AspectRatio);
                ApplyTileSizes();
                SaveData();
            };
            _toolbar.Controls.Add(_ratio);

            _disconnectAllButton = new FlatButton
            {
                Text = "全部断开",
                IconKind = "stop",
                IconSize = 13,
                Variant = ButtonVariant.Secondary
            };
            _disconnectAllButton.Click += delegate { DisconnectAll(); };
            _toolbar.Controls.Add(_disconnectAllButton);

            _connectAllButton = new FlatButton
            {
                Text = "全部连接",
                IconKind = "play",
                IconSize = 13,
                Variant = ButtonVariant.Primary
            };
            _connectAllButton.Click += delegate { ConnectAll(); };
            _toolbar.Controls.Add(_connectAllButton);

            _settingsButton = new IconButton
            {
                IconKind = "settings",
                IconSize = 16,
                HoverFill = Theme.Surface2,
                ShowBorder = true,
                CornerRadius = 8,
                Size = new Size(32, 34)
            };
            _settingsButton.Click += delegate { ShowSettingsMenu(); };
            _toolbar.Controls.Add(_settingsButton);

            _wall = new WallFlowPanel();
            _right.Controls.Add(_wall);

            _emptyView = new EmptyWallView(delegate { ShowAddDialog(); }, delegate { ShowBulkDialog(); });
            _emptyView.Dock = DockStyle.None;
            _right.Controls.Add(_emptyView);
            _emptyView.BringToFront();

            _focusBar = new FocusHeaderBar();
            _focusBar.BackRequested += delegate { ExitFocus(); };
            _focusTileHost = new BufferedPanel
            {
                BackColor = Theme.Bg,
                Padding = new Padding(4, 4, 4, 4)
            };
            _focusOverlay = new BufferedPanel
            {
                BackColor = Theme.Bg,
                Visible = false
            };
            _focusOverlay.Controls.Add(_focusTileHost);
            _focusOverlay.Controls.Add(_focusBar);
            _focusOverlay.Resize += delegate { LayoutFocusOverlay(); };
            _right.Controls.Add(_focusOverlay);

            _toolTip = new ToolTip { InitialDelay = 350, AutoPopDelay = 5000, ShowAlways = true };
            _toolTip.SetToolTip(_columns, "每行显示的虚拟机数量（1-20）");
            _toolTip.SetToolTip(_ratio, "选择远程桌面窗口的宽高比");
            _toolTip.SetToolTip(_settingsButton, "更多设置");
            _toolTip.SetToolTip(hideSidebarButton, "隐藏左侧菜单（隐藏后点击窗口左边缘细条恢复）");
            BuildMenus();

            Resize += delegate { LayoutShell(); };
            Load += delegate { LayoutShell(); };
        }

        private Label MakeToolbarLabel(string text)
        {
            return new Label
            {
                Text = text,
                ForeColor = Theme.TextFaint,
                BackColor = Color.Transparent,
                Font = Theme.Font(8.2f),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private void BuildMenus()
        {
            _tileMenu = DarkMenu.Create();
            _menuConnect = DarkMenu.Item("连接", "play", delegate { if (_selected != null) _selected.Connect(); });
            _menuDisconnect = DarkMenu.Item("断开连接", "stop", delegate { if (_selected != null) _selected.Disconnect(); });
            _menuZoom = DarkMenu.Item("放大查看", "maximize", delegate { ToggleFocus(_selected); });
            _menuErrorDetails = DarkMenu.Item("查看连接失败详情", "warning", delegate { ShowSelectedErrorDetails(); });
            _menuEdit = DarkMenu.Item("编辑主机", "edit", delegate { EditSelected(); });
            _menuCopy = DarkMenu.Item("复制地址", "copy", delegate { CopySelectedAddress(); });
            _menuDelete = DarkMenu.Item("删除主机", "trash", delegate { DeleteSelected(); });
            _menuDelete.ForeColor = Theme.Danger;
            _tileMenu.Items.Add(_menuConnect);
            _tileMenu.Items.Add(_menuDisconnect);
            _tileMenu.Items.Add(_menuZoom);
            _tileMenu.Items.Add(_menuErrorDetails);
            _tileMenu.Items.Add(new ToolStripSeparator());
            _tileMenu.Items.Add(_menuEdit);
            _tileMenu.Items.Add(_menuCopy);
            _tileMenu.Items.Add(new ToolStripSeparator());
            _tileMenu.Items.Add(_menuDelete);
            _tileMenu.Opening += delegate
            {
                var tile = _selected;
                if (tile == null) { _tileMenu.Close(); return; }
                bool running = tile.State == TileState.Connected || tile.State == TileState.Connecting;
                _menuConnect.Text = tile.State == TileState.Connecting ? "连接中…" : "连接";
                _menuConnect.Enabled = !running;
                _menuDisconnect.Enabled = running;
                _menuZoom.Text = ReferenceEquals(_focusedTile, tile) ? "返回屏幕墙" : "放大查看";
                _menuZoom.Enabled = tile != null;
                _menuErrorDetails.Enabled = tile.State == TileState.Error;
                _menuDelete.Enabled = tile.State != TileState.Connecting;
            };

            _hostList.ContextMenuStrip = _tileMenu;
        }

        private void LayoutShell()
        {
            if (_sidebar == null) return;
            int statusH = _statusBar.Height;
            int contentH = Math.Max(0, ClientSize.Height - statusH);
            bool hidden = _data.Settings.SidebarHidden;
            int sideW = hidden ? 0 : Math.Max(200, Math.Min(600, _data.Settings.SidebarWidth));
            int splitterW = hidden ? 0 : 4;

            _statusBar.SetBounds(0, ClientSize.Height - statusH, ClientSize.Width, statusH);
            _sidebar.Visible = !hidden;
            _sidebar.SetBounds(0, 0, sideW, contentH);
            _right.SetBounds(sideW + splitterW, 0, Math.Max(0, ClientSize.Width - sideW - splitterW), contentH);
            if (_sidebarSplitter != null)
            {
                _sidebarSplitter.Visible = !hidden;
                _sidebarSplitter.SetBounds(sideW, 0, splitterW, contentH);
                _sidebarSplitter.BringToFront();
            }
            if (_sidebarRestore != null)
            {
                _sidebarRestore.Visible = hidden;
                _sidebarRestore.SetBounds(0, 0, 6, contentH);
                if (hidden) _sidebarRestore.BringToFront();
            }

            int sideH = _sidebar.Height;
            foreach (Control c in _sidebar.Controls)
            {
                if (c.Name == "sidebarBorder") c.SetBounds(_sidebar.Width - 1, 0, 1, sideH);
            }
            Control brand = _sidebar.Controls["brand"];
            Control search = _sidebar.Controls["search"];
            Control section = _sidebar.Controls["section"];
            Control list = _sidebar.Controls["hostList"];
            Control footer = _sidebar.Controls["footer"];
            if (brand != null) brand.SetBounds(0, 0, _sidebar.Width, 76);
            if (search != null) search.SetBounds(16, 84, _sidebar.Width - 33, 38);
            if (section != null) section.SetBounds(0, 130, _sidebar.Width - 1, 34);
            if (footer != null)
            {
                footer.SetBounds(0, sideH - 88, _sidebar.Width, 88);
                LayoutSidebarFooter(footer);
                // 窗口放大/缩小时底栏位置变化，确保它盖在列表之上并整体重绘，
                // 否则会残留旧位置的按钮“重影”。
                footer.BringToFront();
                footer.Invalidate(true);
            }
            if (list != null) list.SetBounds(0, 164, _sidebar.Width - 1, Math.Max(0, sideH - 164 - 88));
            // 强制重绘整个侧栏，擦掉尺寸变化后留在原位置的旧控件像素。
            _sidebar.Invalidate(true);

            int toolbarH = 76;
            _toolbar.SetBounds(0, 0, _right.Width, toolbarH);
            _wall.SetBounds(0, toolbarH, _right.Width, Math.Max(0, _right.Height - toolbarH));
            _emptyView.SetBounds(0, toolbarH, _right.Width, Math.Max(0, _right.Height - toolbarH));
            if (_focusOverlay != null)
            {
                _focusOverlay.SetBounds(0, 0, _right.Width, _right.Height);
                if (_focusMode) Native.BringToTop(_focusOverlay.Handle);
            }
            LayoutFocusOverlay();
            LayoutToolbar();
            ApplyTileSizes();
            foreach (var tile in _tiles) tile.NotifyLayoutChanged();
        }

        private static void LayoutSidebarFooter(Control footer)
        {
            int pad = 16;
            int gap = 8;
            int avail = Math.Max(120, footer.Width - pad * 2);
            int buttonW = Math.Min(128, (avail - gap) / 2);
            int hideW = 32;
            int versionW = 56;
            int linkW = Math.Max(60, avail - hideW - gap - versionW);

            Control add = footer.Controls["addButton"];
            Control bulk = footer.Controls["bulkButton"];
            Control link = footer.Controls["dataLink"];
            Control version = footer.Controls["version"];
            Control hide = footer.Controls["hideSidebar"];
            if (add != null) add.SetBounds(pad, 12, buttonW, 36);
            if (bulk != null) bulk.SetBounds(pad + buttonW + gap, 12, buttonW, 36);
            if (link != null) link.SetBounds(10, 54, linkW, 28);
            if (version != null) version.SetBounds(10 + linkW + gap, 57, versionW, 18);
            if (hide != null) hide.SetBounds(footer.Width - pad - hideW + 4, 52, hideW, 28);
        }

        private void SetSidebarHidden(bool hidden)
        {
            if (_data.Settings.SidebarHidden == hidden) return;
            _data.Settings.SidebarHidden = hidden;
            LayoutShell();
            SaveData();
            UpdateStatus(hidden ? "已隐藏左侧菜单，点击窗口左边缘细条可恢复" : "已显示左侧菜单", Theme.TextDim);
        }

        private void LayoutFocusOverlay()
        {
            if (_focusOverlay == null || _focusBar == null || _focusTileHost == null) return;
            int h = _focusOverlay.ClientSize.Height;
            int w = _focusOverlay.ClientSize.Width;
            _focusBar.SetBounds(0, 0, w, 48);
            _focusTileHost.SetBounds(0, 48, w, Math.Max(0, h - 48));
        }

        private void LayoutToolbar()
        {
            int w = _toolbar.Width;
            if (w <= 0) return;
            int right = w - 20;
            int y = 20;
            _settingsButton.SetBounds(right - 32, y + 1, 32, 34);
            right -= 40;
            _connectAllButton.SetBounds(right - 104, y, 104, 36);
            right -= 112;
            _disconnectAllButton.SetBounds(right - 96, y, 96, 36);
            right -= 120;
            _ratio.SetBounds(right - 136, y + 1, 136, 34);
            right -= 148;
            _ratioLabel.SetBounds(right - 56, y + 7, 56, 22);
            right -= 60;
            _columns.SetBounds(right - 106, y + 1, 106, 34);
            right -= 114;
            _columnsLabel.SetBounds(right - 30, y + 7, 30, 22);
        }

        private void LoadProfiles()
        {
            foreach (var profile in _data.Profiles)
                AddTile(profile);
            RebuildHostList();
            UpdateEmptyView();
            UpdateSummary();
        }

        private RdpTile AddTile(RdpProfile profile)
        {
            if (profile == null) return null;
            // 同一台主机只保留一个画面实例，避免重复创建 RDP 控件占用资源。
            var existing = _tiles.FirstOrDefault(t => t.Profile != null && t.Profile.Id == profile.Id);
            if (existing != null) return existing;

            var tile = new RdpTile(profile, _data.Settings.AspectRatio);
            tile.AcceptCertificateWarnings = _data.Settings.AcceptCertificateWarnings;
            tile.SetContextMenu(_tileMenu);
            tile.SharedToolTip = _toolTip;
            tile.StateChanged += TileStateChanged;
            tile.SelectRequested += delegate
            {
                SelectProfile(profile.Id, false);
            };
            tile.ZoomRequested += delegate
            {
                EnterFocus(tile);
            };
            tile.ErrorDetailsRequested += delegate
            {
                ShowErrorDetails(tile);
            };
            _tiles.Add(tile);
            _wall.Controls.Add(tile);
            return tile;
        }

        private void TileStateChanged(object sender, EventArgs e)
        {
            // 只重绘该主机对应的列表项，避免整表重绘造成左侧列表文字闪烁。
            var changedTile = sender as RdpTile;
            if (changedTile != null) _hostList.InvalidateProfile(changedTile.Profile.Id);
            else _hostList.Invalidate();
            UpdateSummary();
            UpdateButtons();
            if (_selected == sender && _selected != null)
                _toolTip.SetToolTip(_selected, StatusText(_selected));
            if (_focusMode && _focusedTile == sender)
                UpdateStatus("放大查看：" + _focusedTile.Profile.DisplayName, RdpTile.StateColor(_focusedTile.State));
            else if (sender is RdpTile && ((RdpTile)sender).State == TileState.Error)
            {
                var tile = (RdpTile)sender;
                UpdateStatus("连接失败：" + tile.Profile.DisplayName + " · " + tile.LastError, Theme.Danger);
            }
            else if (sender is RdpTile && ((RdpTile)sender).State == TileState.Connected &&
                     ((RdpTile)sender).Profile.StartFocused && !_focusMode)
            {
                var tile = (RdpTile)sender;
                BeginInvoke(new Action(delegate { EnterFocus(tile); }));
            }
        }

        private void UpdateEmptyView()
        {
            bool empty = _tiles.Count == 0;
            _emptyView.Visible = empty && !_focusMode;
            // 屏幕墙保持可见，其它主机在后台持续刷新；放大时由放大遮罩覆盖。
            _wall.Visible = !empty;
            if (empty && !_focusMode) _emptyView.BringToFront();
        }

        private void ApplyTileSizes()
        {
            if (_wall == null || _wall.ClientSize.Width <= 0) return;
            int cols = Math.Max(1, Math.Min(20, _data.Settings.Columns));
            int gap = 12;
            int scrollReserve = SystemInformation.VerticalScrollBarWidth + 2;
            int inner = _wall.ClientSize.Width - _wall.Padding.Horizontal - scrollReserve;
            int tileW = (inner - cols * gap) / cols;
            if (tileW < 26) tileW = 26;
            double ratio = _data.Settings.AspectRatio == "4:3" ? 4.0 / 3.0 : 16.0 / 9.0;

            // 若固定列数会让所有行超出可视区域，则在可读范围内略微缩小窗口，
            // 尽量让整面墙一次显示完整；极小窗口仍保留滚动条。
            if (_tiles.Count > 0)
            {
                int rows = (_tiles.Count + cols - 1) / cols;
                int availableHeight = _wall.ClientSize.Height - _wall.Padding.Vertical;
                int fixedRowHeight = RdpTile.HeaderHeight + 1 + gap;
                double bodyByHeight = (availableHeight - rows * fixedRowHeight - 2) / (double)rows;
                int fitWidth = (int)Math.Floor(bodyByHeight * ratio);
                int minimumWidth = cols <= 10 ? 140 : 56;
                if (fitWidth >= minimumWidth && fitWidth < tileW)
                    tileW = fitWidth;
            }

            int bodyH = Math.Max(12, (int)Math.Round((tileW - 2) / ratio));
            int tileH = bodyH + RdpTile.HeaderHeight + 1;
            foreach (var tile in _tiles)
            {
                if (ReferenceEquals(tile, _focusedTile)) continue;
                tile.MinimumSize = new Size(20, 48);
                tile.Margin = new Padding(0, 0, gap, gap);
                tile.Size = new Size(tileW, tileH);
            }
        }

        private void RebuildHostList()
        {
            if (_hostList == null) return;
            string selectedId = _selected == null ? null : _selected.Profile.Id;
            string query = _search == null ? string.Empty : (_search.SearchText ?? string.Empty).Trim();
            var filtered = string.IsNullOrEmpty(query)
                ? _data.Profiles.ToList()
                : _data.Profiles.Where(p =>
                    Contains(p.DisplayName, query) || Contains(p.Host, query) ||
                    Contains(p.Username, query) || Contains(p.Port.ToString(), query)).ToList();

            _suppressSelection = true;
            _hostList.BeginUpdate();
            _hostList.Items.Clear();
            foreach (var profile in filtered) _hostList.Items.Add(profile);
            _hostList.EndUpdate();
            _sectionHeader.Count = filtered.Count;
            if (selectedId != null)
            {
                for (int i = 0; i < _hostList.Items.Count; i++)
                {
                    var p = _hostList.Items[i] as RdpProfile;
                    if (p != null && p.Id == selectedId) { _hostList.SelectedIndex = i; break; }
                }
            }
            _suppressSelection = false;
            _hostList.Invalidate();
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void HostListSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressSelection) return;
            var profile = _hostList.SelectedItem as RdpProfile;
            if (profile == null) return;
            SelectProfile(profile.Id, true);
        }

        private void HostListMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                int index = _hostList.IndexFromPoint(e.Location);
                if (index >= 0 && index < _hostList.Items.Count)
                {
                    _hostList.SelectedIndex = index;
                    var profile = _hostList.Items[index] as RdpProfile;
                    if (profile != null) SelectProfile(profile.Id, false);
                }
            }
        }

        private void HostListMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int index = _hostList.IndexFromPoint(e.Location);
            if (index < 0 || index >= _hostList.Items.Count) return;
            var profile = _hostList.Items[index] as RdpProfile;
            if (profile == null) return;
            SelectProfile(profile.Id, false);
            var tile = _tiles.FirstOrDefault(t => t.Profile.Id == profile.Id);
            // 延迟到当前点击/绘制完成后再进入放大，避免切换瞬间露出屏幕墙背景。
            if (tile != null) BeginInvoke(new Action(delegate { EnterFocus(tile); }));
        }

        private void SelectProfile(string id, bool scrollIntoView)
        {
            var tile = _tiles.FirstOrDefault(t => t.Profile.Id == id);
            if (tile == null) return;
            _selected = tile;
            foreach (var t in _tiles) t.Selected = ReferenceEquals(t, tile);
            _suppressSelection = true;
            for (int i = 0; i < _hostList.Items.Count; i++)
            {
                var p = _hostList.Items[i] as RdpProfile;
                if (p != null && p.Id == id) { _hostList.SelectedIndex = i; break; }
            }
            _suppressSelection = false;
            _toolTip.SetToolTip(tile, StatusText(tile));
            // 放大查看期间屏幕墙是隐藏的，不滚动，避免无谓重绘或露出背景。
            if (scrollIntoView && !_focusMode)
                _wall.ScrollControlIntoView(tile);
        }

        private string StatusText(RdpTile tile)
        {
            if (tile == null) return string.Empty;
            switch (tile.State)
            {
                case TileState.Connected: return "已连接 · 双击标题栏放大查看";
                case TileState.Connecting: return "正在连接…";
                case TileState.Error: return string.IsNullOrEmpty(tile.LastError) ? "连接失败" : tile.LastError;
                default: return "未连接 · 双击放大查看";
            }
        }

        private void ToggleFocus(RdpTile tile)
        {
            if (tile == null) return;
            if (_focusMode && ReferenceEquals(tile, _focusedTile)) ExitFocus();
            else EnterFocus(tile);
        }

        private void EnterFocus(RdpTile tile)
        {
            if (tile == null || _closing) return;
            if (_focusMode && ReferenceEquals(tile, _focusedTile))
            {
                _focusOverlay.BringToFront();
                return;
            }

            // 已经在放大查看时切换到另一台主机：直接交换放大画面，
            // 全程保持屏幕墙隐藏，绝不能先 ExitFocus 把屏幕墙显示出来再进放大，
            // 否则中间一帧会露出后面的背景墙。
            var previous = _focusMode ? _focusedTile : null;

            SelectProfile(tile.Profile.Id, false);

            try
            {
                SuspendLayout();
                _wall.SuspendLayout();
                _focusOverlay.SuspendLayout();
                _focusTileHost.SuspendLayout();

                if (previous != null)
                {
                    // 把上一个放大主机放回它原来的屏幕墙位置（屏幕墙仍隐藏，不露出）。
                    _focusTileHost.Controls.Remove(previous);
                    previous.Dock = DockStyle.None;
                    previous.Margin = _focusOriginalMargin;
                    var prevParent = _focusOriginalParent ?? _wall;
                    prevParent.Controls.Add(previous);
                    int pi = Math.Max(0, Math.Min(_focusOriginalIndex, prevParent.Controls.Count - 1));
                    prevParent.Controls.SetChildIndex(previous, pi);
                    previous.SetFocusedView(false);
                    // 上一个放大主机远程分辨率可能还是放大尺寸，缩回小窗口填充，
                    // 避免它回到屏幕墙时画面过大；此时屏幕墙仍是隐藏的，不会闪现。
                    previous.RestoreResolutionAfterZoomOut();
                }

                _focusMode = true;
                _focusedTile = tile;
                _focusOriginalParent = tile.Parent;
                _focusOriginalIndex = tile.Parent == null ? 0 : tile.Parent.Controls.GetChildIndex(tile);
                _focusOriginalMargin = tile.Margin;

                if (tile.Parent != null) tile.Parent.Controls.Remove(tile);
                // 放大容器里只保留当前这一台，杜绝重复挂载占用资源。
                for (int i = _focusTileHost.Controls.Count - 1; i >= 0; i--)
                {
                    Control child = _focusTileHost.Controls[i];
                    if (!ReferenceEquals(child, tile)) _focusTileHost.Controls.Remove(child);
                }
                tile.Dock = DockStyle.Fill;
                tile.Margin = new Padding(0);
                // 先隐藏：此时布局还挂着，新主机仍带着屏幕墙里的小窗口尺寸，
                // 直接显示会有一帧露出小窗口；等布局撑满后再显示。
                tile.Visible = false;
                _focusTileHost.Controls.Add(tile);
                tile.SetFocusedView(true);

                _focusOverlay.Visible = true;
                _focusOverlay.BringToFront();
                // 保持屏幕墙可见：让其它主机的 RDP 会话继续在后台刷新，
                // 这样随后点击列表切换主机时画面已是热的、切换更流畅。
                // 用原生 Z 序把放大遮罩提到最上层，确保始终盖住屏幕墙里的 AxHost。
                Native.BringToTop(_focusOverlay.Handle);
                LayoutFocusOverlay();
            }
            finally
            {
                _focusTileHost.ResumeLayout(true);
                _focusOverlay.ResumeLayout(true);
                _wall.ResumeLayout(true);
                ResumeLayout(true);

                // 布局已恢复：显式把画面区和远程控件设到放大区域尺寸并刷新，
                // 再显示，避免 ActiveX 子窗口先以屏幕墙小尺寸出现在左上角。
                if (tile != null)
                {
                    _focusTileHost.PerformLayout();
                    Rectangle dr = _focusTileHost.DisplayRectangle;
                    if (dr.Width > 0 && dr.Height > 0)
                        tile.SetBounds(dr.X, dr.Y, dr.Width, dr.Height);
                    tile.ForceLayoutToFocus();
                    tile.Visible = true;
                    tile.Refresh();
                    _focusOverlay.BringToFront();
                    Native.BringToTop(_focusOverlay.Handle);
                }
            }

            UpdateStatus("放大查看：" + tile.Profile.DisplayName, RdpTile.StateColor(tile.State));
            tile.Focus();
        }

        private void ExitFocus()
        {
            ExitFocus(true);
        }

        private void ExitFocus(bool restoreSelection)
        {
            if (!_focusMode || _focusedTile == null) return;
            var tile = _focusedTile;
            _focusMode = false;
            _focusedTile = null;

            try
            {
                // 批量挂起布局，避免移动控件+改尺寸+滚动时多次重绘造成闪烁。
                SuspendLayout();
                _wall.SuspendLayout();
                _focusOverlay.SuspendLayout();
                _focusTileHost.SuspendLayout();

                _focusTileHost.Controls.Remove(tile);
                tile.Dock = DockStyle.None;
                tile.Margin = _focusOriginalMargin;
                var parent = _focusOriginalParent ?? _wall;
                parent.Controls.Add(tile);
                int index = Math.Max(0, Math.Min(_focusOriginalIndex, parent.Controls.Count - 1));
                parent.Controls.SetChildIndex(tile, index);
                _focusOriginalParent = null;
                // 先恢复屏幕墙可见并完成布局，最后再隐藏放大遮罩，避免中间露出背景。
                _wall.Visible = true;
                ApplyTileSizes();
                _focusOverlay.Visible = false;
                // 只切换焦点状态，不在这里改分辨率；等画面缩小完成后再改。
                tile.SetFocusedView(false);
                if (restoreSelection) SelectProfile(tile.Profile.Id, false);
            }
            finally
            {
                _focusTileHost.ResumeLayout(true);
                _focusOverlay.ResumeLayout(true);
                _wall.ResumeLayout(true);
                ResumeLayout(true);
            }

            // 先让上面的缩小布局真正生效，再延迟把远程分辨率恢复为小窗口分辨率。
            const int ShrinkSettleMs = 120;
            var delayTimer = new System.Windows.Forms.Timer { Interval = ShrinkSettleMs };
            delayTimer.Tick += delegate
            {
                delayTimer.Stop();
                delayTimer.Dispose();
                if (!_closing && tile != null) tile.RestoreResolutionAfterZoomOut();
            };
            delayTimer.Start();

            UpdateSummary();
            UpdateStatus("已返回屏幕墙", Theme.Success);
        }

        private void ShowSelectedErrorDetails()
        {
            if (_selected != null) ShowErrorDetails(_selected);
        }

        private void ShowErrorDetails(RdpTile tile)
        {
            if (tile == null) return;
            string details = tile.LastErrorDetail;
            if (string.IsNullOrWhiteSpace(details))
            {
                details =
                    "主机名称：" + tile.Profile.DisplayName + Environment.NewLine +
                    "远程地址：" + tile.Profile.Endpoint + Environment.NewLine +
                    "用户名：" + (string.IsNullOrEmpty(tile.Profile.Username) ? "(未填写)" : tile.Profile.Username) + Environment.NewLine +
                    "发生时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine +
                    "错误说明：" + (string.IsNullOrEmpty(tile.LastError) ? "未知错误" : tile.LastError) + Environment.NewLine +
                    "配置目录：" + DataStore.DataDirectory;
            }
            using (var dialog = new ConnectionErrorDialog(tile.Profile, details))
                dialog.ShowDialog(this);
        }

        private void UpdateSummary()
        {
            int total = _tiles.Count;
            int connected = _tiles.Count(t => t.State == TileState.Connected);
            int connecting = _tiles.Count(t => t.State == TileState.Connecting);
            int errors = _tiles.Count(t => t.State == TileState.Error);
            string summary = "共 " + total + " 台主机";
            if (connected > 0) summary += "  ·  " + connected + " 台已连接";
            if (connecting > 0) summary += "  ·  " + connecting + " 台连接中";
            if (errors > 0) summary += "  ·  " + errors + " 台异常";
            _toolbar.Summary = summary;
            _statusBar.Detail = "已连接 " + connected + " / " + total + "   ·   配置已加密保存在本机";
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool anyDisconnected = _tiles.Any(t => t.State == TileState.Disconnected || t.State == TileState.Error);
            bool anyRunning = _tiles.Any(t => t.State == TileState.Connected || t.State == TileState.Connecting || t.State == TileState.Disconnecting);
            _connectAllButton.Enabled = anyDisconnected;
            _disconnectAllButton.Enabled = anyRunning;
        }

        private void UpdateStatus(string message, Color color)
        {
            _statusBar.Message = message;
            _statusBar.DotColor = color;
        }

        private TileState GetTileState(RdpProfile profile)
        {
            var tile = _tiles.FirstOrDefault(t => t.Profile.Id == profile.Id);
            return tile == null ? TileState.Disconnected : tile.State;
        }

        private void ShowAddDialog()
        {
            using (var dialog = new ConnectionDialog(null, _data.Settings.AspectRatio))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result == null) return;
                if (_data.Profiles.Any(p => p.Id == dialog.Result.Id))
                {
                    UpdateStatus("该主机已存在，未重复添加", Theme.TextFaint);
                    return;
                }
                _data.Profiles.Add(dialog.Result);
                var tile = AddTile(dialog.Result);
                RebuildHostList();
                UpdateEmptyView();
                ApplyTileSizes();
                SelectProfile(dialog.Result.Id, true);
                UpdateSummary();
                if (SaveData())
                    UpdateStatus("已添加并保存主机「" + dialog.Result.DisplayName + "」", Theme.Success);
                if (dialog.ConnectAfterSave) tile.Connect();
            }
        }

        private void ShowBulkDialog()
        {
            using (var dialog = new BulkImportDialog(_data.Profiles))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.ResultProfiles == null) return;
                var newTiles = new List<RdpTile>();
                foreach (var profile in dialog.ResultProfiles)
                {
                    // 同一台主机只入库一次、只建一个画面实例。
                    if (_data.Profiles.Any(p => p.Id == profile.Id)) continue;
                    _data.Profiles.Add(profile);
                    var tile = AddTile(profile);
                    if (tile != null) newTiles.Add(tile);
                }
                RebuildHostList();
                UpdateEmptyView();
                ApplyTileSizes();
                UpdateSummary();
                if (SaveData())
                    UpdateStatus("已批量导入并保存 " + newTiles.Count + " 台主机", Theme.Success);
                if (dialog.AutoConnect) QueueConnect(newTiles);
            }
        }

        private void EditSelected()
        {
            if (_selected == null) return;
            var tile = _selected;
            using (var dialog = new ConnectionDialog(tile.Profile))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result == null) return;
                bool wasRunning = tile.IsConnectedOrConnecting;
                if (wasRunning) tile.Disconnect();
                var updated = dialog.Result;
                var index = _data.Profiles.FindIndex(p => p.Id == tile.Profile.Id);
                if (index >= 0) _data.Profiles[index] = updated;
                tile.RefreshProfile(updated);
                RebuildHostList();
                bool saved = SaveData();
                SelectProfile(updated.Id, false);
                if (saved) UpdateStatus("已更新并保存主机「" + updated.DisplayName + "」", Theme.Success);
                if (wasRunning) tile.Connect();
            }
        }

        private void DeleteSelected()
        {
            if (_selected == null) return;
            var tile = _selected;
            bool confirmed = ConfirmDialog.Show(this, "删除主机",
                "确定要删除「" + tile.Profile.DisplayName + "」吗？\n该操作会移除保存的连接信息且无法撤销。",
                "删除", "trash", true);
            if (!confirmed) return;
            if (_focusMode && ReferenceEquals(tile, _focusedTile))
                ExitFocus(false);
            tile.Shutdown();
            _tiles.Remove(tile);
            _wall.Controls.Remove(tile);
            tile.Dispose();
            _data.Profiles.RemoveAll(p => p.Id == tile.Profile.Id);
            _selected = null;
            RebuildHostList();
            UpdateEmptyView();
            ApplyTileSizes();
            UpdateSummary();
            if (SaveData()) UpdateStatus("已删除主机并保存", Theme.Success);
        }

        private void CopySelectedAddress()
        {
            if (_selected == null) return;
            try
            {
                Clipboard.SetText(_selected.Profile.Endpoint);
                UpdateStatus("已复制主机地址 " + _selected.Profile.Endpoint, Theme.Success);
            }
            catch (Exception ex)
            {
                AppLog.Error("复制地址失败", ex);
            }
        }

        private void ConnectAll()
        {
            QueueConnect(_tiles.Where(t => t.State == TileState.Disconnected || t.State == TileState.Error));
        }

        private void QueueConnect(IEnumerable<RdpTile> tiles)
        {
            _connectTimer.Stop();
            var list = tiles == null ? new List<RdpTile>() : tiles.Where(t => t != null).Distinct().ToList();
            _connectQueue = new Queue<RdpTile>(list);
            _connectBatchTotal = list.Count;
            _connectBatchIndex = 0;
            if (list.Count == 0)
            {
                UpdateStatus("没有需要连接的主机", Theme.TextFaint);
                return;
            }
            UpdateStatus("正在连接 0 / " + _connectBatchTotal + " 台主机…", Theme.Warning);
            _connectTimer.Start();
        }

        private void ConnectQueueTick(object sender, EventArgs e)
        {
            if (_connectQueue == null || _connectQueue.Count == 0)
            {
                _connectTimer.Stop();
                UpdateStatus("批量连接已完成", Theme.Success);
                return;
            }
            var tile = _connectQueue.Dequeue();
            _connectBatchIndex++;
            if (tile.State == TileState.Disconnected || tile.State == TileState.Error) tile.Connect();
            UpdateStatus("正在连接 " + _connectBatchIndex + " / " + _connectBatchTotal + " 台主机…", Theme.Warning);
            if (_connectQueue.Count == 0)
            {
                _connectTimer.Stop();
                UpdateStatus("已发起全部连接", Theme.Success);
            }
        }

        private void DisconnectAll()
        {
            if (_connectTimer != null) _connectTimer.Stop();
            _connectQueue = null;
            int count = _tiles.Count(t => t.State == TileState.Connected || t.State == TileState.Connecting);
            foreach (var tile in _tiles.ToList())
            {
                if (tile.State == TileState.Connected || tile.State == TileState.Connecting || tile.State == TileState.Disconnecting)
                    tile.Disconnect();
            }
            UpdateStatus(count > 0 ? "已断开全部会话" : "没有已连接的会话", count > 0 ? Theme.Success : Theme.TextFaint);
            UpdateSummary();
        }

        private void ShowSettingsMenu()
        {
            var menu = DarkMenu.Create();
            var auto = new ToolStripMenuItem("启动时自动连接全部")
            {
                Checked = _data.Settings.AutoConnectOnStartup,
                CheckOnClick = true,
                ForeColor = Theme.Text,
                Padding = new Padding(2, 3, 8, 3)
            };
            auto.CheckedChanged += delegate
            {
                _data.Settings.AutoConnectOnStartup = auto.Checked;
                SaveData();
            };
            menu.Items.Add(auto);
            menu.Items.Add(DarkMenu.Item("立即保存配置", "check", delegate
            {
                if (SaveData())
                    UpdateStatus("配置已保存：" + DataStore.DataDirectory, Theme.Success);
            }));
            var certificate = new ToolStripMenuItem("自动接受证书警告")
            {
                Checked = _data.Settings.AcceptCertificateWarnings,
                CheckOnClick = true,
                ForeColor = Theme.Text,
                Padding = new Padding(2, 3, 8, 3)
            };
            certificate.CheckedChanged += delegate
            {
                _data.Settings.AcceptCertificateWarnings = certificate.Checked;
                foreach (var tile in _tiles) tile.AcceptCertificateWarnings = certificate.Checked;
                SaveData();
            };
            menu.Items.Add(certificate);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(DarkMenu.Item("高级设置…", "settings", delegate { ShowAdvancedSettings(); }));
            menu.Items.Add(DarkMenu.Item("打开数据目录", "folder", delegate { OpenDataFolder(); }));
            menu.Items.Add(DarkMenu.Item("关于 RDP 屏幕墙", "info", delegate
            {
                MessageDialog.Show(this, "RDP 屏幕墙",
                    "版本 " + AppInfo.Version + "\n支持双击/列表放大查看、1-20 列屏幕墙、16:9 / 4:3 比例。\n" +
                    "基于 Windows 远程桌面 ActiveX 构建，连接参数使用 Windows DPAPI 加密保存在本机。\n" +
                    "配置位置：" + DataStore.DataDirectory + "（" + DataStore.StorageSource + "）",
                    false);
            }));
            menu.Show(_settingsButton, new Point(0, _settingsButton.Height + 4));
        }

        private void ApplyConnectionOptions()
        {
            if (_data == null || _data.Settings == null) return;
            RdpConnectionOptions.LowBandwidthMode = _data.Settings.LowBandwidthMode;
            RdpConnectionOptions.AutoReconnect = _data.Settings.AutoReconnect;
            RdpConnectionOptions.BitmapCache = _data.Settings.BitmapCache;
        }

        private void ShowAdvancedSettings()
        {
            using (var dialog = new AdvancedSettingsDialog(_data.Settings))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _data.Settings.LowBandwidthMode = dialog.LowBandwidthMode;
                _data.Settings.AutoReconnect = dialog.AutoReconnect;
                _data.Settings.BitmapCache = dialog.BitmapCache;
                ApplyConnectionOptions();
                SaveData();
                UpdateStatus("高级设置已保存（对之后建立的连接生效）", Theme.Success);
            }
        }

        private void OpenDataFolder()
        {
            string directory = DataStore.DataDirectory;
            try
            {
                System.IO.Directory.CreateDirectory(directory);
            }
            catch (Exception ex)
            {
                AppLog.Error("创建配置目录失败", ex);
                MessageDialog.Show(this, "无法创建配置目录",
                    "配置目录：" + directory + Environment.NewLine + ex.Message, true);
                return;
            }

            try
            {
                // 使用 ShellExecute 打开目录，避免直接 CreateProcess("explorer.exe")
                // 在部分受限环境/会话中触发 0xc0000142。
                IntPtr result = Native.ShellExecute(Handle, "open", directory, null, null, 1);
                if ((long)result > 32)
                {
                    UpdateStatus("已打开配置目录：" + directory, Theme.Success);
                    return;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("ShellExecute 打开配置目录失败", ex);
            }

            // 当前会话无法启动资源管理器时，不直接再拉起 explorer.exe，
            // 避免 0xc0000142 弹窗；改用应用内目录详情窗口，支持复制路径。
            using (var dialog = new ConfigFolderDialog(directory))
                dialog.ShowDialog(this);
            UpdateStatus("配置目录：" + directory, Theme.TextDim);
        }

        private void RestoreWindowBounds()
        {
            var bounds = Screen.PrimaryScreen.WorkingArea;
            int width = Math.Max(MinimumSize.Width, _data.Settings.WindowWidth);
            int height = Math.Max(MinimumSize.Height, _data.Settings.WindowHeight);
            width = Math.Min(width, bounds.Width);
            height = Math.Min(height, bounds.Height);
            Size = new Size(width, height);
            Location = new Point(bounds.Left + (bounds.Width - width) / 2, bounds.Top + (bounds.Height - height) / 2);
        }

        private void SaveWindowState()
        {
            try
            {
                _data.Settings.WindowMaximized = WindowState == FormWindowState.Maximized;
                Rectangle b = WindowState == FormWindowState.Normal ? Bounds :
                    (WindowState == FormWindowState.Maximized ? RestoreBounds : Bounds);
                if (b.Width > 0 && b.Height > 0)
                {
                    _data.Settings.WindowWidth = b.Width;
                    _data.Settings.WindowHeight = b.Height;
                }
            }
            catch { }
        }

        private bool SaveData()
        {
            if (_closing) return true;
            try
            {
                _data.Settings.Columns = _columns.Value;
                _data.Settings.AspectRatio = _ratio.SelectedItem;
                DataStore.Save(_data);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error("保存配置失败", ex);
                UpdateStatus("保存配置失败：" + ex.Message + "（配置目录：" + DataStore.DataDirectory + "）", Theme.Danger);
                return false;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool remoteFocused = _tiles.Any(t => t.RemoteHasFocus);
            if (_focusMode && keyData == Keys.Escape && !remoteFocused)
            {
                ExitFocus();
                return true;
            }
            if (keyData == Keys.F11 && !remoteFocused)
            {
                ToggleFocus(_selected);
                return true;
            }
            // 远程桌面获得焦点时，把快捷键留给远程主机，不触发本地全局快捷键。
            if (remoteFocused) return base.ProcessCmdKey(ref msg, keyData);
            if (keyData == (Keys.Control | Keys.N)) { ShowAddDialog(); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.N)) { ShowBulkDialog(); return true; }
            if (keyData == (Keys.Control | Keys.Enter)) { ConnectAll(); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.D)) { DisconnectAll(); return true; }
            if (keyData == Keys.Delete && _hostList.Focused) { DeleteSelected(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _closing = true;
            Application.RemoveMessageFilter(this);
            if (_connectTimer != null) _connectTimer.Stop();
            if (_searchTimer != null) _searchTimer.Stop();
            if (_startupTimer != null) _startupTimer.Stop();
            SaveWindowState();
            try
            {
                _data.Settings.Columns = _columns.Value;
                _data.Settings.AspectRatio = _ratio.SelectedItem;
                DataStore.Save(_data);
            }
            catch (Exception ex) { AppLog.Error("退出时保存配置失败", ex); }
            // 快速关闭：不逐个同步断开 RDP 会话（COM Disconnect 可能阻塞），
            // 只停定时器并释放引用，避免点击右上角关闭时卡死。
            foreach (var tile in _tiles) tile.ShutdownFast();
            base.OnFormClosing(e);
        }
    }
}
