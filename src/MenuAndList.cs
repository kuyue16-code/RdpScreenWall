using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal static class IconFactory
    {
        public static Bitmap Create(string kind, Color color, int size = 16)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Icons.Draw(g, kind, new Rectangle(0, 0, size, size), color, 1.5f);
            }
            return bmp;
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Surface2; } }
        public override Color MenuItemSelected { get { return Theme.Surface2; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Surface2; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Surface2; } }
        public override Color SeparatorDark { get { return Theme.BorderSoft; } }
        public override Color SeparatorLight { get { return Theme.BorderSoft; } }
        public override Color CheckBackground { get { return Theme.AccentSoft; } }
        public override Color CheckSelectedBackground { get { return Theme.AccentSoft; } }
        public override Color CheckPressedBackground { get { return Theme.AccentSoft; } }
    }

    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Border))
                e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            if (!item.Selected)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }
            var rect = new Rectangle(4, 2, e.Item.Width - 8, e.Item.Height - 4);
            Theme.FillRounded(e.Graphics, rect, 6, Theme.Surface2);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? (e.Item.ForeColor.A == 255 ? e.Item.ForeColor : Theme.Text) : Theme.TextFaint;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.BorderSoft))
            {
                int y = e.Item.Height / 2;
                e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.TextDim;
            base.OnRenderArrow(e);
        }
    }

    internal static class DarkMenu
    {
        public static ContextMenuStrip Create()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Font(9f),
                ShowImageMargin = true,
                ShowCheckMargin = false,
                Padding = new Padding(4, 5, 4, 5),
                DropShadowEnabled = true,
                MinimumSize = new Size(184, 0)
            };
            return menu;
        }

        public static ToolStripMenuItem Item(string text, string icon, EventHandler onClick)
        {
            var item = new ToolStripMenuItem(text);
            item.ForeColor = Theme.Text;
            item.Padding = new Padding(2, 3, 8, 3);
            item.Image = string.IsNullOrEmpty(icon) ? null : IconFactory.Create(icon, Theme.TextDim);
            item.ImageScaling = ToolStripItemImageScaling.None;
            if (onClick != null) item.Click += onClick;
            return item;
        }
    }

    internal class HostListBox : ListBox
    {
        private int _hoverIndex = -1;

        public HostListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 62;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Sidebar;
            ForeColor = Theme.Text;
            Font = Theme.Font(9f);
            IntegralHeight = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        public Func<RdpProfile, TileState> StateProvider { get; set; }
        public Func<RdpProfile, string> ErrorProvider { get; set; }

        private const int WM_ERASEBKGND = 0x0014;

        protected override void WndProc(ref Message m)
        {
            // OwnerDraw 模式下每一项都会自己填充背景；阻止 ListBox 先擦除背景，
            // 可显著减少切换选中/悬停时其它项文字闪烁（比 WS_EX_COMPOSITED 安全，
            // 后者在部分机器上会导致“创建窗口句柄时出错”）。
            if (m.Msg == WM_ERASEBKGND)
            {
                // 阻止默认白色擦除，改用列表背景色填充，避免尺寸变化后出现白块，
                // 同时减少“擦背景→画字”造成的闪烁。
                try
                {
                    using (var g = Graphics.FromHdc(m.WParam))
                    using (var brush = new SolidBrush(BackColor))
                        g.FillRectangle(brush, ClientRectangle);
                }
                catch { }
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.ApplyDarkScrollbars(this);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int index = IndexFromPoint(e.Location);
            if (index != _hoverIndex)
            {
                int old = _hoverIndex;
                _hoverIndex = index;
                // 只重绘受影响的项，避免整表重绘导致文字闪烁。
                InvalidateItem(old);
                InvalidateItem(index);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            int old = _hoverIndex;
            _hoverIndex = -1;
            InvalidateItem(old);
            base.OnMouseLeave(e);
        }

        private void InvalidateItem(int index)
        {
            if (index < 0 || index >= Items.Count) return;
            Rectangle r = GetItemRectangle(index);
            if (r.Width > 0 && r.Height > 0) Invalidate(r);
        }

        /// <summary>只重绘指定主机的列表项，避免连接状态变化时整表重绘导致文字闪烁。</summary>
        public void InvalidateProfile(string profileId)
        {
            if (string.IsNullOrEmpty(profileId)) return;
            for (int i = 0; i < Items.Count; i++)
            {
                var p = Items[i] as RdpProfile;
                if (p != null && p.Id == profileId) { InvalidateItem(i); return; }
            }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var profile = Items[e.Index] as RdpProfile;
            if (profile == null) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // 先填充整项背景：OwnerDraw 模式下不画背景会透出父容器/桌面背景，
            // 切换选中项时尤其明显。
            using (var bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, e.Bounds);

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hover = e.Index == _hoverIndex;
            var itemRect = new Rectangle(8, e.Bounds.Y + 3, e.Bounds.Width - 16, e.Bounds.Height - 6);
            if (selected)
            {
                Theme.FillRounded(g, itemRect, 8, Theme.Surface2);
                Theme.FillRounded(g, new Rectangle(8, e.Bounds.Y + 13, 3, e.Bounds.Height - 26), 2, Theme.Accent);
            }
            else if (hover)
            {
                Theme.FillRounded(g, itemRect, 8, Theme.SurfaceHover);
            }

            TileState state = StateProvider == null ? TileState.Disconnected : StateProvider(profile);
            Color dot = RdpTile.StateColor(state);
            if (state == TileState.Connected)
            {
                using (var glow = new SolidBrush(Color.FromArgb(45, dot)))
                    g.FillEllipse(glow, 18, e.Bounds.Y + 23, 16, 16);
            }
            using (var brush = new SolidBrush(dot))
                g.FillEllipse(brush, 22, e.Bounds.Y + 27, 8, 8);

            int textLeft = 38;
            int textWidth = Math.Max(20, e.Bounds.Width - textLeft - 24);
            string status = StateText(state);
            Size statusSize = TextRenderer.MeasureText(status, Theme.Font(7.4f));
            if (e.Bounds.Width > 200 && state != TileState.Disconnected)
            {
                textWidth -= statusSize.Width + 8;
                Color statusColor = state == TileState.Connected ? Theme.Success :
                    state == TileState.Error ? Theme.Danger : Theme.Warning;
                TextRenderer.DrawText(g, status, Theme.Font(7.4f),
                    new Rectangle(e.Bounds.Width - statusSize.Width - 14, e.Bounds.Y + 10, statusSize.Width + 2, 16),
                    statusColor, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }

            TextRenderer.DrawText(g, Theme.Ellipsize(g, profile.DisplayName, Theme.Font(9.2f, FontStyle.Bold), textWidth),
                Theme.Font(9.2f, FontStyle.Bold), new Rectangle(textLeft, e.Bounds.Y + 9, textWidth, 19),
                selected ? Theme.Text : Color.FromArgb(220, 231, 240),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            string sub = profile.Endpoint + (string.IsNullOrEmpty(profile.Username) ? "" : "  ·  " + profile.Username);
            TextRenderer.DrawText(g, Theme.Ellipsize(g, sub, Theme.Font(7.7f), textWidth),
                Theme.Font(7.7f), new Rectangle(textLeft, e.Bounds.Y + 31, textWidth, 16), Theme.TextFaint,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private static string StateText(TileState state)
        {
            switch (state)
            {
                case TileState.Connected: return "已连接";
                case TileState.Connecting: return "连接中";
                case TileState.Disconnecting: return "断开中";
                case TileState.Error: return "异常";
                default: return "未连接";
            }
        }
    }
}
