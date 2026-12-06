using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class WallFlowPanel : FlowLayoutPanel
    {
        public WallFlowPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoScroll = true;
            WrapContents = true;
            FlowDirection = FlowDirection.LeftToRight;
            BackColor = Theme.Bg;
            Padding = new Padding(16, 16, 16, 16);
            AutoScrollMargin = new Size(8, 8);
            TabStop = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.ApplyDarkScrollbars(this);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Bg))
                e.Graphics.FillRectangle(brush, ClientRectangle);
            Theme.DrawDotGrid(e.Graphics, ClientRectangle, 24, Theme.GridDot);
        }
    }

    internal class WallToolbar : BufferedPanel
    {
        private string _summary = "共 0 台主机";

        public WallToolbar()
        {
            Height = 76;
        }

        public string Summary
        {
            get { return _summary; }
            set { _summary = value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Bg))
                e.Graphics.FillRectangle(brush, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            TextRenderer.DrawText(g, "屏幕墙", Theme.Font(15.5f, FontStyle.Bold), new Rectangle(24, 13, 220, 30), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, _summary, Theme.Font(8.4f), new Rectangle(25, 43, 290, 18), Theme.TextFaint,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    internal class StatusBarView : BufferedPanel
    {
        private string _message = "就绪";
        private string _detail = "配置已加密保存在本机";
        private Color _dotColor = Theme.Success;

        public StatusBarView()
        {
            Height = 30;
        }

        public string Message
        {
            get { return _message; }
            set { _message = value; Invalidate(); }
        }

        public string Detail
        {
            get { return _detail; }
            set { _detail = value; Invalidate(); }
        }

        public Color DotColor
        {
            get { return _dotColor; }
            set { _dotColor = value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Bg))
                e.Graphics.FillRectangle(brush, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, 0, 0, Width, 0);
            using (var brush = new SolidBrush(_dotColor))
                g.FillEllipse(brush, 18, 12, 6, 6);
            TextRenderer.DrawText(g, _message, Theme.Font(7.9f), new Rectangle(30, 5, Width - 260, 20), Theme.TextFaint,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, _detail, Theme.Font(7.9f), new Rectangle(Width - 250, 5, 234, 20), Theme.TextFaint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    internal class FocusHeaderBar : BufferedPanel
    {
        private bool _hoverBack;

        public FocusHeaderBar()
        {
            Height = 48;
            BackColor = Theme.Sidebar;
        }

        public event EventHandler BackRequested;

        private Rectangle BackRect
        {
            get { return new Rectangle(12, 7, 132, 34); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Sidebar))
                e.Graphics.FillRectangle(brush, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            if (_hoverBack)
                Theme.FillRounded(g, BackRect, 8, Theme.Surface2);
            Icons.Draw(g, "chevron-left", new Rectangle(22, 17, 14, 14), _hoverBack ? Theme.Text : Theme.TextDim, 1.6f);
            TextRenderer.DrawText(g, "返回屏幕墙", Theme.Font(8.8f), new Rectangle(42, 8, 92, 32),
                _hoverBack ? Theme.Text : Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, 156, 12, 156, Height - 12);
            TextRenderer.DrawText(g, "放大查看", Theme.Font(9.2f, FontStyle.Bold), new Rectangle(172, 6, 260, 20), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "点击左侧主机可切换，点击左上角返回屏幕墙", Theme.Font(7.8f), new Rectangle(173, 25, 420, 16), Theme.TextFaint,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "点击左上角返回", Theme.Font(7.8f), new Rectangle(Width - 126, 8, 108, 32), Theme.TextFaint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hover = BackRect.Contains(e.Location);
            if (hover != _hoverBack)
            {
                _hoverBack = hover;
                Cursor = hover ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverBack = false;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && BackRect.Contains(e.Location) && BackRequested != null)
                BackRequested(this, EventArgs.Empty);
            base.OnMouseDown(e);
        }
    }

    internal class EmptyWallView : BufferedPanel
    {
        private readonly FlatButton _addButton;
        private readonly FlatButton _bulkButton;

        public EmptyWallView(Action add, Action bulk)
        {
            BackColor = Theme.Bg;
            _addButton = new FlatButton
            {
                Text = "添加第一台主机",
                Variant = ButtonVariant.Primary,
                IconKind = "plus",
                IconSize = 15,
                Size = new Size(158, 38)
            };
            _addButton.Click += delegate { if (add != null) add(); };
            Controls.Add(_addButton);

            _bulkButton = new FlatButton
            {
                Text = "批量导入",
                Variant = ButtonVariant.Secondary,
                IconKind = "upload",
                IconSize = 15,
                Size = new Size(116, 38)
            };
            _bulkButton.Click += delegate { if (bulk != null) bulk(); };
            Controls.Add(_bulkButton);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int centerX = Width / 2;
            int centerY = Height / 2;
            _addButton.Location = new Point(centerX - _addButton.Width - 7, centerY + 94);
            _bulkButton.Location = new Point(centerX + 7, centerY + 94);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Bg))
                e.Graphics.FillRectangle(brush, ClientRectangle);
            Theme.DrawDotGrid(e.Graphics, ClientRectangle, 24, Theme.GridDot);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int cx = Width / 2;
            int cy = Height / 2;

            using (var glow = new SolidBrush(Color.FromArgb(18, Theme.Accent)))
                g.FillEllipse(glow, cx - 160, cy - 210, 320, 250);

            DrawMonitor(g, cx - 150, cy - 138, 112, 70, 0.9f, 0.55f);
            DrawMonitor(g, cx + 38, cy - 138, 112, 70, 0.9f, 0.55f);
            DrawMonitor(g, cx - 68, cy - 166, 136, 86, 1f, 1f);

            TextRenderer.DrawText(g, "还没有添加远程主机", Theme.Font(15f, FontStyle.Bold), new Rectangle(cx - 220, cy + 4, 440, 32), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "连接信息集中管理，以实时屏幕墙方式同时查看多台远程桌面。",
                Theme.Font(8.8f), new Rectangle(cx - 280, cy + 42, 560, 22), Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "单个添加   ·   批量导入   ·   自由布局", Theme.Font(7.9f),
                new Rectangle(cx - 220, cy + 68, 440, 18), Theme.TextFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private static void DrawMonitor(Graphics g, int x, int y, int w, int h, float borderAlpha, float accentAlpha)
        {
            var screen = new Rectangle(x, y, w, h);
            Theme.FillRounded(g, screen, 8, Color.FromArgb(18, 26, 35));
            int alpha = (int)(70 * borderAlpha);
            Theme.DrawRoundedBorder(g, screen, 8, Color.FromArgb(alpha, Theme.Accent));
            int pad = 8;
            var inner = new Rectangle(x + pad, y + pad, w - pad * 2, h - pad * 2);
            Theme.FillRounded(g, inner, 5, Color.FromArgb(12, 20, 27));
            using (var pen = new Pen(Color.FromArgb((int)(150 * accentAlpha), Theme.Accent), 1.5f))
                g.DrawLine(pen, inner.Left + 8, inner.Top + 11, inner.Right - 8, inner.Top + 11);
            using (var brush = new SolidBrush(Color.FromArgb((int)(160 * accentAlpha), Theme.Accent)))
            {
                g.FillEllipse(brush, inner.Left + 8, inner.Top + 6, 3, 3);
                g.FillEllipse(brush, inner.Left + 14, inner.Top + 6, 3, 3);
            }
            using (var pen = new Pen(Color.FromArgb((int)(90 * borderAlpha), Theme.TextDim), 1.4f))
            {
                int standY = y + h;
                g.DrawLine(pen, x + w / 2, standY, x + w / 2, standY + 12);
                g.DrawLine(pen, x + w / 2 - 16, standY + 12, x + w / 2 + 16, standY + 12);
            }
        }
    }
}
