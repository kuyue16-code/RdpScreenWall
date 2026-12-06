using System;
using System.Drawing;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class ConfirmDialog : DialogBase
    {
        private readonly string _message;

        private ConfirmDialog(string title, string message, string confirmText, string iconKind, bool danger)
        {
            Text = title;
            ClientSize = new Size(470, 252);
            _message = message;

            var cancel = new FlatButton
            {
                Text = "取消",
                Variant = ButtonVariant.Ghost,
                Bounds = new Rectangle(226, 192, 78, 36)
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            var confirm = new FlatButton
            {
                Text = confirmText,
                Variant = danger ? ButtonVariant.Danger : ButtonVariant.Primary,
                Bounds = new Rectangle(314, 192, 128, 36)
            };
            confirm.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(confirm);
            _iconKind = iconKind;
            _danger = danger;
        }

        private readonly string _iconKind;
        private readonly bool _danger;

        public static bool Show(IWin32Window owner, string title, string message, string confirmText, string iconKind, bool danger)
        {
            using (var dialog = new ConfirmDialog(title, message, confirmText, iconKind, danger))
                return dialog.ShowDialog(owner) == DialogResult.OK;
        }

        protected override bool OnEnterKey() { DialogResult = DialogResult.OK; Close(); return true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var iconBox = new Rectangle(28, 28, 44, 44);
            Theme.FillRounded(g, iconBox, 11, _danger ? Theme.DangerSoft : Theme.AccentSoft);
            Icons.Draw(g, _iconKind, new Rectangle(40, 40, 20, 20), _danger ? Theme.Danger : Theme.Accent, 1.7f);
            TextRenderer.DrawText(g, Text, Theme.Font(12.5f, FontStyle.Bold), new Rectangle(88, 26, Width - 120, 28), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, _message, Theme.Font(8.8f), new Rectangle(28, 94, Width - 56, 74), Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, 0, 174, Width, 174);
        }
    }

    internal class MessageDialog : DialogBase
    {
        private readonly string _message;
        private readonly string _iconKind;
        private readonly bool _isError;

        private MessageDialog(string title, string message, string iconKind, bool isError)
        {
            Text = title;
            ClientSize = new Size(470, 236);
            _message = message;
            _iconKind = iconKind;
            _isError = isError;

            var ok = new FlatButton
            {
                Text = "知道了",
                Variant = ButtonVariant.Primary,
                Bounds = new Rectangle(324, 176, 118, 36)
            };
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(ok);
        }

        public static void Show(IWin32Window owner, string title, string message, bool isError)
        {
            using (var dialog = new MessageDialog(title, message, isError ? "warning" : "info", isError))
                dialog.ShowDialog(owner);
        }

        protected override bool OnEnterKey() { DialogResult = DialogResult.OK; Close(); return true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var iconBox = new Rectangle(28, 28, 44, 44);
            Theme.FillRounded(g, iconBox, 11, _isError ? Theme.DangerSoft : Theme.AccentSoft);
            Icons.Draw(g, _iconKind, new Rectangle(40, 40, 20, 20), _isError ? Theme.Danger : Theme.Accent, 1.7f);
            TextRenderer.DrawText(g, Text, Theme.Font(12.5f, FontStyle.Bold), new Rectangle(88, 26, Width - 120, 28), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, _message, Theme.Font(8.8f), new Rectangle(28, 94, Width - 56, 60), Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            using (var pen = new Pen(Theme.BorderSoft))
                g.DrawLine(pen, 0, 160, Width, 160);
        }
    }
}
