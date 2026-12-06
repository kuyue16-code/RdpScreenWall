using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class DialogBase : Form
    {
        protected readonly Color HeaderColor = Theme.Bg;

        public DialogBase()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Font(9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Native.ApplyDarkTitleBar(this);
            foreach (Control c in Controls)
                ApplyDarkScrollbars(c);
        }

        private void ApplyDarkScrollbars(Control parent)
        {
            Native.ApplyDarkScrollbars(parent);
            foreach (Control child in parent.Controls)
                ApplyDarkScrollbars(child);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            if (keyData == Keys.Enter)
            {
                if (OnEnterKey()) return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected virtual bool OnEnterKey()
        {
            return false;
        }

        protected void DrawDialogHeader(Graphics g, string title, string subtitle, string iconKind)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var iconBox = new Rectangle(28, 24, 42, 42);
            Theme.FillRounded(g, iconBox, 10, Theme.AccentSoft);
            Theme.DrawRoundedBorder(g, iconBox, 10, Color.FromArgb(52, 125, 143));
            Icons.Draw(g, iconKind, new Rectangle(39, 35, 20, 20), Theme.Accent, 1.7f);
            TextRenderer.DrawText(g, title, Theme.Font(14f, FontStyle.Bold), new Rectangle(84, 21, Width - 112, 29), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, subtitle, Theme.Font(8.5f), new Rectangle(85, 50, Width - 114, 18), Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, 0, 86, Width, 86);
        }
    }
}
