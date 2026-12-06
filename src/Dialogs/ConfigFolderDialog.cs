using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class ConfigFolderDialog : DialogBase
    {
        private readonly string _directory;
        private readonly Label _status;

        public ConfigFolderDialog(string directory)
        {
            _directory = directory ?? string.Empty;
            Text = "配置目录";
            ClientSize = new Size(680, 460);

            Controls.Add(new Label
            {
                Text = "实际配置目录",
                ForeColor = Theme.TextDim,
                BackColor = Theme.Bg,
                Font = Theme.Font(8.5f),
                AutoSize = false,
                Bounds = new Rectangle(28, 104, 160, 18)
            });

            var pathPanel = new RoundedPanel
            {
                Bounds = new Rectangle(28, 126, 624, 42),
                Radius = 8,
                FillColor = Theme.Surface,
                BorderColor = Theme.Border
            };
            Controls.Add(pathPanel);
            var pathBox = new TextBox
            {
                Text = _directory,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Font(8.5f),
                Bounds = new Rectangle(12, 12, 600, 20)
            };
            pathPanel.Controls.Add(pathBox);

            Controls.Add(new Label
            {
                Text = "目录内容",
                ForeColor = Theme.TextDim,
                BackColor = Theme.Bg,
                Font = Theme.Font(8.5f),
                AutoSize = false,
                Bounds = new Rectangle(28, 184, 160, 18)
            });

            var list = new ListBox
            {
                Bounds = new Rectangle(28, 206, 624, 154),
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.TextDim,
                Font = Theme.Font(8.3f),
                IntegralHeight = false
            };
            try
            {
                if (Directory.Exists(_directory))
                {
                    foreach (string file in Directory.GetFiles(_directory))
                    {
                        var info = new FileInfo(file);
                        list.Items.Add(info.Name + "    " + info.Length.ToString("N0") + " bytes    " +
                            info.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    }
                }
                else
                {
                    list.Items.Add("目录不存在");
                }
            }
            catch (Exception ex)
            {
                list.Items.Add("无法读取目录：" + ex.Message);
            }
            Controls.Add(list);

            _status = new Label
            {
                Text = "如果资源管理器在当前环境不可用，可复制上方路径后手动打开。",
                ForeColor = Theme.TextFaint,
                BackColor = Theme.Bg,
                Font = Theme.Font(7.8f),
                AutoSize = false,
                Bounds = new Rectangle(28, 371, 624, 22)
            };
            Controls.Add(_status);

            var copy = new FlatButton
            {
                Text = "复制目录路径",
                IconKind = "copy",
                IconSize = 14,
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(392, 406, 136, 36)
            };
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(_directory);
                    _status.Text = "目录路径已复制到剪贴板。";
                    _status.ForeColor = Theme.Success;
                }
                catch (Exception ex)
                {
                    _status.Text = "复制失败：" + ex.Message;
                    _status.ForeColor = Theme.Danger;
                }
            };
            Controls.Add(copy);

            var close = new FlatButton
            {
                Text = "关闭",
                Variant = ButtonVariant.Primary,
                Bounds = new Rectangle(540, 406, 112, 36)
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
            DrawDialogHeader(e.Graphics, "配置目录", "本机配置文件的保存位置", "folder");
            using (var pen = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(pen, 0, 388, Width, 388);
        }
    }
}
