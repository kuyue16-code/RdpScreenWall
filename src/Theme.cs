using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(8, 12, 17);
        public static readonly Color Sidebar = Color.FromArgb(11, 16, 22);
        public static readonly Color Surface = Color.FromArgb(16, 22, 30);
        public static readonly Color Surface2 = Color.FromArgb(21, 29, 39);
        public static readonly Color Surface3 = Color.FromArgb(26, 36, 48);
        public static readonly Color SurfaceHover = Color.FromArgb(24, 33, 44);
        public static readonly Color Border = Color.FromArgb(32, 44, 58);
        public static readonly Color BorderSoft = Color.FromArgb(23, 32, 43);
        public static readonly Color Text = Color.FromArgb(235, 242, 248);
        public static readonly Color TextDim = Color.FromArgb(148, 163, 184);
        public static readonly Color TextFaint = Color.FromArgb(91, 107, 124);
        public static readonly Color Accent = Color.FromArgb(34, 211, 238);
        public static readonly Color AccentHover = Color.FromArgb(103, 232, 249);
        public static readonly Color AccentPressed = Color.FromArgb(6, 182, 212);
        public static readonly Color AccentDark = Color.FromArgb(8, 145, 178);
        public static readonly Color AccentSoft = Color.FromArgb(17, 53, 64);
        public static readonly Color Success = Color.FromArgb(52, 211, 153);
        public static readonly Color SuccessSoft = Color.FromArgb(13, 50, 40);
        public static readonly Color Warning = Color.FromArgb(251, 191, 36);
        public static readonly Color WarningSoft = Color.FromArgb(54, 44, 14);
        public static readonly Color Danger = Color.FromArgb(248, 113, 113);
        public static readonly Color DangerStrong = Color.FromArgb(220, 62, 72);
        public static readonly Color DangerSoft = Color.FromArgb(56, 24, 29);
        public static readonly Color GridDot = Color.FromArgb(19, 27, 36);

        private static readonly string FontFamilyName;
        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static readonly object FontLock = new object();

        static Theme()
        {
            string family = "Segoe UI";
            try
            {
                using (var candidate = new Font("Microsoft YaHei UI", 9f))
                {
                    if (string.Equals(candidate.Name, "Microsoft YaHei UI", StringComparison.OrdinalIgnoreCase))
                        family = "Microsoft YaHei UI";
                }
            }
            catch { }
            FontFamilyName = family;
        }

        public static Font Font(float size)
        {
            return Font(size, FontStyle.Regular);
        }

        public static Font Font(float size, FontStyle style)
        {
            string key = size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + ((int)style);
            lock (FontLock)
            {
                Font value;
                if (!FontCache.TryGetValue(key, out value))
                {
                    value = new Font(FontFamilyName, size, style, GraphicsUnit.Point);
                    FontCache[key] = value;
                }
                return value;
            }
        }

        public static string Ellipsize(Graphics g, string text, Font font, int maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (TextRenderer.MeasureText(text, font).Width <= maxWidth) return text;
            string s = text;
            while (s.Length > 0 && TextRenderer.MeasureText(s + "…", font).Width > maxWidth)
                s = s.Substring(0, s.Length - 1);
            return s + "…";
        }

        public static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            return RoundedRect(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), radius);
        }

        public static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0) return path;
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Rectangle rect, int radius, Color color)
        {
            using (var path = RoundedRect(rect, radius))
            using (var brush = new SolidBrush(color))
                g.FillPath(brush, path);
        }

        public static void FillRounded(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (var path = RoundedRect(rect, radius))
            using (var brush = new SolidBrush(color))
                g.FillPath(brush, path);
        }

        public static void DrawRoundedBorder(Graphics g, Rectangle rect, int radius, Color color, float width = 1f)
        {
            var r = new RectangleF(rect.X + width / 2f, rect.Y + width / 2f, rect.Width - width, rect.Height - width);
            using (var path = RoundedRect(r, radius))
            using (var pen = new Pen(color, width))
                g.DrawPath(pen, path);
        }

        public static Color Blend(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static void DrawDotGrid(Graphics g, Rectangle bounds, int spacing, Color color)
        {
            using (var brush = new SolidBrush(color))
            {
                for (int y = bounds.Top + spacing; y < bounds.Bottom; y += spacing)
                    for (int x = bounds.Left + spacing; x < bounds.Right; x += spacing)
                        g.FillRectangle(brush, x, y, 1, 1);
            }
        }
    }

    internal static class Native
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        private static readonly IntPtr HWND_TOP = IntPtr.Zero;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;

        /// <summary>把窗口提到同级窗口最上层（对 AxHost 等原生子窗口也有效）。</summary>
        public static void BringToTop(IntPtr hWnd)
        {
            try
            {
                if (hWnd != IntPtr.Zero)
                    SetWindowPos(hWnd, HWND_TOP, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            }
            catch { }
        }

        [DllImport("user32.dll")]
        public static extern bool IsChild(IntPtr hWndParent, IntPtr hWnd);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr ShellExecute(IntPtr hwnd, string lpOperation, string lpFile,
            string lpParameters, string lpDirectory, int nShowCmd);

        public const int EM_SETCUEBANNER = 0x1501;

        public static void ApplyDarkTitleBar(Form form)
        {
            try
            {
                if (form == null || !form.IsHandleCreated) return;
                int dark = 1;
                if (DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref dark, sizeof(int));
                int rounded = 2;
                DwmSetWindowAttribute(form.Handle, 33, ref rounded, sizeof(int));
            }
            catch { }
        }

        public static void ApplyDarkScrollbars(Control control)
        {
            try
            {
                if (control != null && control.IsHandleCreated)
                    SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            }
            catch { }
        }

        public static void SetCueBanner(TextBox box, string text)
        {
            try
            {
                if (box != null && box.IsHandleCreated)
                    SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
            }
            catch { }
        }
    }

    internal static class Icons
    {
        public static void Draw(Graphics g, string kind, RectangleF r, Color color, float stroke = 1.7f)
        {
            if (string.IsNullOrEmpty(kind)) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, stroke))
            using (var brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                switch (kind)
                {
                    case "plus":
                        g.DrawLine(pen, x + w * .5f, y + h * .2f, x + w * .5f, y + h * .8f);
                        g.DrawLine(pen, x + w * .2f, y + h * .5f, x + w * .8f, y + h * .5f);
                        break;
                    case "minus":
                        g.DrawLine(pen, x + w * .2f, y + h * .5f, x + w * .8f, y + h * .5f);
                        break;
                    case "search":
                        g.DrawEllipse(pen, x + w * .12f, y + h * .12f, w * .52f, h * .52f);
                        g.DrawLine(pen, x + w * .57f, y + h * .57f, x + w * .87f, y + h * .87f);
                        break;
                    case "monitor":
                        {
                            var screen = new RectangleF(x + w * .08f, y + h * .12f, w * .84f, h * .58f);
                            using (var p = Theme.RoundedRect(screen, w * .07f))
                                g.DrawPath(pen, p);
                            g.DrawLine(pen, x + w * .5f, y + h * .7f, x + w * .5f, y + h * .82f);
                            g.DrawLine(pen, x + w * .32f, y + h * .86f, x + w * .68f, y + h * .86f);
                        }
                        break;
                    case "grid":
                        g.DrawRectangle(pen, x + w * .12f, y + h * .12f, w * .32f, h * .32f);
                        g.DrawRectangle(pen, x + w * .56f, y + h * .12f, w * .32f, h * .32f);
                        g.DrawRectangle(pen, x + w * .12f, y + h * .56f, w * .32f, h * .32f);
                        g.DrawRectangle(pen, x + w * .56f, y + h * .56f, w * .32f, h * .32f);
                        break;
                    case "plus-circle":
                        g.DrawEllipse(pen, x + w * .1f, y + h * .1f, w * .8f, h * .8f);
                        g.DrawLine(pen, x + w * .5f, y + h * .3f, x + w * .5f, y + h * .7f);
                        g.DrawLine(pen, x + w * .3f, y + h * .5f, x + w * .7f, y + h * .5f);
                        break;
                    case "upload":
                        g.DrawLine(pen, x + w * .5f, y + h * .16f, x + w * .5f, y + h * .64f);
                        g.DrawLine(pen, x + w * .28f, y + h * .38f, x + w * .5f, y + h * .16f);
                        g.DrawLine(pen, x + w * .72f, y + h * .38f, x + w * .5f, y + h * .16f);
                        g.DrawLine(pen, x + w * .16f, y + h * .72f, x + w * .16f, y + h * .86f);
                        g.DrawLine(pen, x + w * .16f, y + h * .86f, x + w * .84f, y + h * .86f);
                        g.DrawLine(pen, x + w * .84f, y + h * .86f, x + w * .84f, y + h * .72f);
                        break;
                    case "play":
                        {
                            var path = new GraphicsPath();
                            path.AddPolygon(new[] {
                                new PointF(x + w * .3f, y + h * .18f),
                                new PointF(x + w * .82f, y + h * .5f),
                                new PointF(x + w * .3f, y + h * .82f)
                            });
                            g.FillPath(brush, path);
                            path.Dispose();
                        }
                        break;
                    case "stop":
                        using (var p = Theme.RoundedRect(new RectangleF(x + w * .24f, y + h * .24f, w * .52f, h * .52f), 2f))
                            g.FillPath(brush, p);
                        break;
                    case "power":
                        g.DrawArc(pen, x + w * .16f, y + h * .16f, w * .68f, h * .68f, -50, 280);
                        g.DrawLine(pen, x + w * .5f, y + h * .08f, x + w * .5f, y + h * .48f);
                        break;
                    case "more":
                        g.FillEllipse(brush, x + w * .2f, y + h * .45f, w * .1f, h * .1f);
                        g.FillEllipse(brush, x + w * .45f, y + h * .45f, w * .1f, h * .1f);
                        g.FillEllipse(brush, x + w * .7f, y + h * .45f, w * .1f, h * .1f);
                        break;
                    case "edit":
                        g.DrawLine(pen, x + w * .22f, y + h * .76f, x + w * .72f, y + h * .26f);
                        g.DrawLine(pen, x + w * .68f, y + h * .22f, x + w * .78f, y + h * .32f);
                        g.DrawLine(pen, x + w * .22f, y + h * .76f, x + w * .16f, y + h * .87f);
                        g.DrawLine(pen, x + w * .16f, y + h * .87f, x + w * .29f, y + h * .83f);
                        break;
                    case "trash":
                        g.DrawLine(pen, x + w * .18f, y + h * .26f, x + w * .82f, y + h * .26f);
                        g.DrawLine(pen, x + w * .38f, y + h * .15f, x + w * .62f, y + h * .15f);
                        g.DrawLine(pen, x + w * .25f, y + h * .26f, x + w * .3f, y + h * .86f);
                        g.DrawLine(pen, x + w * .75f, y + h * .26f, x + w * .7f, y + h * .86f);
                        g.DrawLine(pen, x + w * .3f, y + h * .86f, x + w * .7f, y + h * .86f);
                        break;
                    case "close":
                        g.DrawLine(pen, x + w * .26f, y + h * .26f, x + w * .74f, y + h * .74f);
                        g.DrawLine(pen, x + w * .74f, y + h * .26f, x + w * .26f, y + h * .74f);
                        break;
                    case "check":
                        g.DrawLine(pen, x + w * .2f, y + h * .52f, x + w * .42f, y + h * .74f);
                        g.DrawLine(pen, x + w * .42f, y + h * .74f, x + w * .82f, y + h * .28f);
                        break;
                    case "chevron-down":
                        g.DrawLine(pen, x + w * .26f, y + h * .4f, x + w * .5f, y + h * .62f);
                        g.DrawLine(pen, x + w * .5f, y + h * .62f, x + w * .74f, y + h * .4f);
                        break;
                    case "chevron-left":
                        g.DrawLine(pen, x + w * .62f, y + h * .25f, x + w * .38f, y + h * .5f);
                        g.DrawLine(pen, x + w * .38f, y + h * .5f, x + w * .62f, y + h * .75f);
                        break;
                    case "chevron-right":
                        g.DrawLine(pen, x + w * .38f, y + h * .25f, x + w * .62f, y + h * .5f);
                        g.DrawLine(pen, x + w * .62f, y + h * .5f, x + w * .38f, y + h * .75f);
                        break;
                    case "eye":
                        {
                            var path = new GraphicsPath();
                            path.AddBezier(x + w * .08f, y + h * .5f, x + w * .3f, y + h * .18f, x + w * .7f, y + h * .18f, x + w * .92f, y + h * .5f);
                            path.AddBezier(x + w * .92f, y + h * .5f, x + w * .7f, y + h * .82f, x + w * .3f, y + h * .82f, x + w * .08f, y + h * .5f);
                            g.DrawPath(pen, path);
                            path.Dispose();
                            g.DrawEllipse(pen, x + w * .4f, y + h * .38f, w * .2f, h * .24f);
                        }
                        break;
                    case "eye-off":
                        g.DrawLine(pen, x + w * .18f, y + h * .2f, x + w * .82f, y + h * .8f);
                        g.DrawArc(pen, x + w * .16f, y + h * .3f, w * .68f, h * .5f, 200, 140);
                        break;
                    case "shield":
                        {
                            var path = new GraphicsPath();
                            path.AddLine(x + w * .5f, y + h * .08f, x + w * .84f, y + h * .22f);
                            path.AddLine(x + w * .84f, y + h * .22f, x + w * .78f, y + h * .65f);
                            path.AddBezier(x + w * .78f, y + h * .65f, x + w * .7f, y + h * .82f, x + w * .58f, y + h * .9f, x + w * .5f, y + h * .92f);
                            path.AddBezier(x + w * .5f, y + h * .92f, x + w * .42f, y + h * .9f, x + w * .3f, y + h * .82f, x + w * .22f, y + h * .65f);
                            path.AddLine(x + w * .22f, y + h * .65f, x + w * .16f, y + h * .22f);
                            path.CloseFigure();
                            g.DrawPath(pen, path);
                            path.Dispose();
                        }
                        break;
                    case "folder":
                        g.DrawLine(pen, x + w * .12f, y + h * .3f, x + w * .44f, y + h * .3f);
                        g.DrawLine(pen, x + w * .44f, y + h * .3f, x + w * .52f, y + h * .4f);
                        g.DrawLine(pen, x + w * .52f, y + h * .4f, x + w * .88f, y + h * .4f);
                        g.DrawRectangle(pen, x + w * .12f, y + h * .3f, w * .76f, h * .5f);
                        break;
                    case "info":
                        g.DrawEllipse(pen, x + w * .1f, y + h * .1f, w * .8f, h * .8f);
                        g.DrawLine(pen, x + w * .5f, y + h * .44f, x + w * .5f, y + h * .7f);
                        g.FillEllipse(brush, x + w * .46f, y + h * .26f, w * .08f, h * .08f);
                        break;
                    case "warning":
                        {
                            var path = new GraphicsPath();
                            path.AddPolygon(new[] {
                                new PointF(x + w * .5f, y + h * .1f),
                                new PointF(x + w * .92f, y + h * .86f),
                                new PointF(x + w * .08f, y + h * .86f)
                            });
                            g.DrawPath(pen, path);
                            path.Dispose();
                            g.DrawLine(pen, x + w * .5f, y + h * .38f, x + w * .5f, y + h * .62f);
                            g.FillEllipse(brush, x + w * .46f, y + h * .7f, w * .08f, h * .08f);
                        }
                        break;
                    case "refresh":
                        g.DrawArc(pen, x + w * .14f, y + h * .14f, w * .72f, h * .72f, 40, 290);
                        g.DrawLine(pen, x + w * .78f, y + h * .12f, x + w * .82f, y + h * .34f);
                        g.DrawLine(pen, x + w * .82f, y + h * .34f, x + w * .62f, y + h * .28f);
                        break;
                    case "settings":
                        g.DrawEllipse(pen, x + w * .38f, y + h * .38f, w * .24f, h * .24f);
                        g.DrawEllipse(pen, x + w * .18f, y + h * .18f, w * .64f, h * .64f);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = Math.PI * i / 4.0;
                            float cx = x + w * .5f, cy = y + h * .5f;
                            g.DrawLine(pen, cx + (float)Math.Cos(a) * w * .32f, cy + (float)Math.Sin(a) * h * .32f,
                                cx + (float)Math.Cos(a) * w * .43f, cy + (float)Math.Sin(a) * h * .43f);
                        }
                        break;
                    case "link":
                        g.DrawArc(pen, x + w * .08f, y + h * .36f, w * .52f, h * .34f, 40, 220);
                        g.DrawArc(pen, x + w * .4f, y + h * .3f, w * .52f, h * .34f, 220, 220);
                        g.DrawLine(pen, x + w * .36f, y + h * .5f, x + w * .64f, y + h * .5f);
                        break;
                    case "copy":
                        g.DrawRectangle(pen, x + w * .3f, y + h * .3f, w * .5f, h * .5f);
                        g.DrawLine(pen, x + w * .2f, y + h * .7f, x + w * .2f, y + h * .2f);
                        g.DrawLine(pen, x + w * .2f, y + h * .2f, x + w * .7f, y + h * .2f);
                        break;
                    case "maximize":
                        g.DrawLine(pen, x + w * .2f, y + h * .32f, x + w * .2f, y + h * .2f);
                        g.DrawLine(pen, x + w * .2f, y + h * .2f, x + w * .32f, y + h * .2f);
                        g.DrawLine(pen, x + w * .8f, y + h * .68f, x + w * .8f, y + h * .8f);
                        g.DrawLine(pen, x + w * .8f, y + h * .8f, x + w * .68f, y + h * .8f);
                        break;
                    case "lock":
                        g.DrawRectangle(pen, x + w * .24f, y + h * .44f, w * .52f, h * .4f);
                        g.DrawArc(pen, x + w * .33f, y + h * .14f, w * .34f, h * .5f, 180, 180);
                        break;
                    case "computer":
                        g.DrawRectangle(pen, x + w * .12f, y + h * .16f, w * .76f, h * .52f);
                        g.DrawLine(pen, x + w * .5f, y + h * .68f, x + w * .5f, y + h * .82f);
                        g.DrawLine(pen, x + w * .3f, y + h * .86f, x + w * .7f, y + h * .86f);
                        break;
                }
            }
        }
    }

    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
    }

    internal class RoundedPanel : BufferedPanel
    {
        public int Radius { get; set; }
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public float BorderWidth { get; set; }

        public RoundedPanel()
        {
            Radius = 10;
            FillColor = Theme.Surface;
            BorderColor = Theme.Border;
            BorderWidth = 1f;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            if (FillColor.A < 255)
            {
                using (var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
                using (var brush = new SolidBrush(FillColor))
                    e.Graphics.FillPath(brush, path);
            }
            else
            {
                Theme.FillRounded(e.Graphics, new Rectangle(0, 0, Width, Height), Radius, FillColor);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (BorderColor.A > 0 && BorderWidth > 0)
                Theme.DrawRoundedBorder(e.Graphics, new Rectangle(0, 0, Width, Height), Radius, BorderColor, BorderWidth);
        }
    }
}
