using System;
using System.Drawing;
using System.Windows.Forms;

namespace RdpScreenWall
{
    /// <summary>高级设置：连接性能与网络相关选项。</summary>
    internal class AdvancedSettingsDialog : DialogBase
    {
        private readonly ModernCheckBox _lowBandwidth;
        private readonly ModernCheckBox _autoReconnect;
        private readonly ModernCheckBox _bitmapCache;
        private readonly FlatButton _save;
        private readonly FlatButton _cancel;

        public bool LowBandwidthMode { get { return _lowBandwidth.Checked; } }
        public bool AutoReconnect { get { return _autoReconnect.Checked; } }
        public bool BitmapCache { get { return _bitmapCache.Checked; } }

        public AdvancedSettingsDialog(AppSettings settings)
        {
            Text = "高级设置";
            ClientSize = new Size(560, 360);
            ResizeRedraw = true;

            AddHint("连接性能与网络选项（对之后建立的连接生效）", 28, 96);

            _lowBandwidth = new ModernCheckBox
            {
                Text = "低带宽模式：关闭远程壁纸、动画、主题、光标阴影",
                Bounds = new Rectangle(40, 124, 480, 24),
                ForeColor = Theme.Text,
                Checked = settings == null || settings.LowBandwidthMode
            };
            Controls.Add(_lowBandwidth);

            AddHint("10 台主机常驻时建议开启，可显著降低网络与 CPU 占用。", 64, 150);

            _autoReconnect = new ModernCheckBox
            {
                Text = "断线后自动重连",
                Bounds = new Rectangle(40, 190, 480, 24),
                ForeColor = Theme.Text,
                Checked = settings != null && settings.AutoReconnect
            };
            Controls.Add(_autoReconnect);

            AddHint("多台主机时建议关闭，避免断网后多个会话同时反复重连把网络打满。", 64, 216);

            _bitmapCache = new ModernCheckBox
            {
                Text = "启用位图缓存（减少重复画面传输）",
                Bounds = new Rectangle(40, 256, 480, 24),
                ForeColor = Theme.Text,
                Checked = settings == null || settings.BitmapCache
            };
            Controls.Add(_bitmapCache);

            _cancel = new FlatButton
            {
                Text = "取消",
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(300, 300, 108, 38)
            };
            _cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_cancel);

            _save = new FlatButton
            {
                Text = "保存",
                Variant = ButtonVariant.Primary,
                Bounds = new Rectangle(418, 300, 108, 38)
            };
            _save.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(_save);
        }

        private void AddHint(string text, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = text,
                ForeColor = Theme.TextFaint,
                BackColor = Theme.Bg,
                Font = Theme.Font(7.8f),
                AutoSize = false,
                Bounds = new Rectangle(x, y, 480, 18)
            });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawDialogHeader(e.Graphics, "高级设置", "连接性能与网络选项", "settings");
            using (var pen = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(pen, 0, 288, Width, 288);
        }

        protected override bool OnEnterKey()
        {
            DialogResult = DialogResult.OK;
            Close();
            return true;
        }
    }
}
