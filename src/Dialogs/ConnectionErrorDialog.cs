using System;
using System.Drawing;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class ConnectionErrorDialog : DialogBase
    {
        private readonly string _report;
        private readonly TextBox _detailsBox;

        public ConnectionErrorDialog(RdpProfile profile, string report)
        {
            Text = "连接失败详情";
            ClientSize = new Size(660, 560);
            _report = report ?? string.Empty;

            var title = new Label
            {
                Text = profile == null ? "远程桌面连接失败" :
                    profile.DisplayName + "  ·  " + profile.Endpoint,
                ForeColor = Theme.Text,
                BackColor = Theme.Bg,
                Font = Theme.Font(10.5f, FontStyle.Bold),
                AutoSize = false,
                Bounds = new Rectangle(28, 104, 604, 22)
            };
            Controls.Add(title);

            var subtitle = new Label
            {
                Text = profile == null ? "未能获取远程桌面连接详情" :
                    "用户名：" + (string.IsNullOrEmpty(profile.Username) ? "(未填写)" : profile.Username) +
                    "    显示：" + profile.DisplaySummary,
                ForeColor = Theme.TextFaint,
                BackColor = Theme.Bg,
                Font = Theme.Font(8.2f),
                AutoSize = false,
                Bounds = new Rectangle(28, 128, 604, 18)
            };
            Controls.Add(subtitle);

            Controls.Add(new Label
            {
                Text = "详细错误信息",
                ForeColor = Theme.TextDim,
                BackColor = Theme.Bg,
                Font = Theme.Font(8.8f, FontStyle.Bold),
                AutoSize = false,
                Bounds = new Rectangle(28, 156, 180, 20)
            });

            var detailPanel = new RoundedPanel
            {
                Bounds = new Rectangle(28, 180, 604, 260),
                Radius = 9,
                FillColor = Theme.Surface,
                BorderColor = Theme.Border
            };
            Controls.Add(detailPanel);

            _detailsBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.TextDim,
                Font = Theme.Font(8.5f),
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                Text = _report,
                HideSelection = true,
                Bounds = new Rectangle(12, 10, 580, 240)
            };
            detailPanel.Controls.Add(_detailsBox);
            _detailsBox.Select(0, 0);

            var copy = new FlatButton
            {
                Text = "复制详情",
                IconKind = "copy",
                IconSize = 14,
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(394, 464, 112, 36)
            };
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(_report);
                    MessageDialog.Show(this, "已复制", "错误详情已复制到剪贴板。", false);
                }
                catch (Exception ex)
                {
                    AppLog.Error("复制连接错误详情失败", ex);
                    MessageDialog.Show(this, "复制失败", ex.Message, true);
                }
            };
            Controls.Add(copy);

            var close = new FlatButton
            {
                Text = "关闭",
                Variant = ButtonVariant.Primary,
                Bounds = new Rectangle(516, 464, 116, 36)
            };
            close.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(close);

        }

        protected override bool OnEnterKey()
        {
            DialogResult = DialogResult.OK;
            Close();
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawDialogHeader(e.Graphics, Text, "远程桌面连接失败的详细信息", "warning");
            using (var pen = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(pen, 0, 444, Width, 444);
        }
    }
}
