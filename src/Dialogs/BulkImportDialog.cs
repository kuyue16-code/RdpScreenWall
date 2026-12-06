using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal class BulkImportDialog : DialogBase
    {
        private readonly TextAreaBox _textArea;
        private readonly ImportPreviewList _preview;
        private readonly Label _previewTitle;
        private readonly Label _previewInfo;
        private readonly Label _summary;
        private readonly ModernCheckBox _skipDuplicates;
        private readonly ModernCheckBox _autoConnect;
        private readonly FlatButton _importButton;
        private readonly Timer _debounce;
        private readonly List<RdpProfile> _existing;
        private List<ImportRow> _rows = new List<ImportRow>();

        public BulkImportDialog(IEnumerable<RdpProfile> existing)
        {
            _existing = existing == null ? new List<RdpProfile>() : existing.ToList();
            Text = "批量添加主机";
            ClientSize = new Size(1000, 664);
            ResizeRedraw = true;

            _textArea = new TextAreaBox
            {
                Bounds = new Rectangle(28, 134, 476, 396)
            };
            _textArea.TextChanged2 += delegate { RestartDebounce(); };
            Controls.Add(_textArea);

            var choose = new FlatButton
            {
                Text = "选择 CSV 文件",
                IconKind = "folder",
                IconSize = 15,
                Variant = ButtonVariant.Secondary,
                Bounds = new Rectangle(28, 544, 138, 34)
            };
            choose.Click += ChooseFile;
            Controls.Add(choose);

            var example = new FlatButton
            {
                Text = "插入示例",
                Variant = ButtonVariant.Ghost,
                Bounds = new Rectangle(176, 544, 92, 34)
            };
            example.Click += delegate
            {
                if (string.IsNullOrEmpty(_textArea.Text)) _textArea.Text = CsvImport.ExampleText;
                else _textArea.Text = _textArea.Text.TrimEnd() + "\r\n" + CsvImport.ExampleText;
                _textArea.InnerTextBox.SelectionStart = _textArea.Text.Length;
                _textArea.InnerTextBox.Focus();
            };
            Controls.Add(example);

            var clear = new FlatButton
            {
                Text = "清空",
                Variant = ButtonVariant.Ghost,
                Bounds = new Rectangle(278, 544, 68, 34)
            };
            clear.Click += delegate { _textArea.Text = string.Empty; _textArea.InnerTextBox.Focus(); };
            Controls.Add(clear);

            _skipDuplicates = new ModernCheckBox
            {
                Text = "跳过重复主机",
                Checked = true,
                Bounds = new Rectangle(356, 550, 118, 22)
            };
            _skipDuplicates.CheckedChanged += delegate { ParseNow(); };
            Controls.Add(_skipDuplicates);

            _autoConnect = new ModernCheckBox
            {
                Text = "导入后自动连接",
                Checked = false,
                Bounds = new Rectangle(480, 550, 130, 22)
            };
            Controls.Add(_autoConnect);

            var previewPanel = new RoundedPanel
            {
                Bounds = new Rectangle(522, 134, 450, 396),
                Radius = 10,
                FillColor = Theme.Surface,
                BorderColor = Theme.Border
            };
            Controls.Add(previewPanel);

            _previewTitle = new Label
            {
                Text = "解析预览",
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Font = Theme.Font(9.5f, FontStyle.Bold),
                AutoSize = false,
                Bounds = new Rectangle(16, 12, 200, 22)
            };
            previewPanel.Controls.Add(_previewTitle);

            var previewHint = new Label
            {
                Text = "名称 / 主机",
                ForeColor = Theme.TextFaint,
                BackColor = Color.Transparent,
                Font = Theme.Font(7.8f),
                AutoSize = false,
                Bounds = new Rectangle(16, 39, 250, 16)
            };
            previewPanel.Controls.Add(previewHint);

            _preview = new ImportPreviewList
            {
                Bounds = new Rectangle(8, 58, 434, 288)
            };
            previewPanel.Controls.Add(_preview);

            _previewInfo = new Label
            {
                Text = "粘贴内容后将自动解析",
                ForeColor = Theme.TextFaint,
                BackColor = Color.Transparent,
                Font = Theme.Font(7.8f),
                AutoSize = false,
                Bounds = new Rectangle(16, 355, 418, 28)
            };
            previewPanel.Controls.Add(_previewInfo);

            _summary = new Label
            {
                Text = "将添加 0 台主机",
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Font = Theme.Font(8.5f),
                AutoSize = false,
                Bounds = new Rectangle(28, 590, 420, 22)
            };
            Controls.Add(_summary);

            var cancel = new FlatButton
            {
                Text = "取消",
                Variant = ButtonVariant.Ghost,
                Bounds = new Rectangle(742, 610, 78, 36)
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            _importButton = new FlatButton
            {
                Text = "导入",
                IconKind = "check",
                IconSize = 15,
                Variant = ButtonVariant.Primary,
                Bounds = new Rectangle(830, 610, 142, 36),
                Enabled = false
            };
            _importButton.Click += Import;
            Controls.Add(_importButton);

            _debounce = new Timer { Interval = 220 };
            _debounce.Tick += delegate { _debounce.Stop(); ParseNow(); };

            _textArea.InnerTextBox.Focus();
        }

        public List<RdpProfile> ResultProfiles { get; private set; }
        public bool AutoConnect { get { return _autoConnect.Checked; } }

        private void RestartDebounce()
        {
            _debounce.Stop();
            _debounce.Start();
        }

        private void ParseNow()
        {
            _rows = CsvImport.Parse(_textArea.Text, _existing, _skipDuplicates.Checked);
            _preview.SetRows(_rows);
            int valid = _rows.Count(r => r.IsValid);
            int errors = _rows.Count(r => !string.IsNullOrEmpty(r.Error));
            int skipped = _rows.Count(r => r.Skipped);
            _previewTitle.Text = "解析预览 · " + valid + " 台可导入";
            _summary.Text = "将添加 " + valid + " 台主机" + (skipped > 0 ? "，跳过 " + skipped + " 条重复记录" : string.Empty);
            _summary.ForeColor = valid > 0 ? Theme.Text : Theme.TextFaint;
            _importButton.Enabled = valid > 0;
            if (_rows.Count == 0)
                _previewInfo.Text = "粘贴内容后将自动解析";
            else if (errors > 0)
                _previewInfo.Text = "共 " + _rows.Count + " 行，其中 " + errors + " 行需要修正（红色标记）。";
            else
                _previewInfo.Text = "共 " + _rows.Count + " 行，格式检查通过。";
            _previewInfo.ForeColor = errors > 0 ? Theme.Danger : Theme.TextFaint;
        }

        private void ChooseFile(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "选择要导入的 CSV 文件";
                dialog.Filter = "CSV / 文本文件 (*.csv;*.txt)|*.csv;*.txt|所有文件 (*.*)|*.*";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        _textArea.Text = CsvImport.ReadTextFile(dialog.FileName);
                        ParseNow();
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error("读取 CSV 文件失败", ex);
                        ShowError("无法读取该文件：" + ex.Message);
                    }
                }
            }
        }

        private void Import(object sender, EventArgs e)
        {
            ParseNow();
            var profiles = _rows.Where(r => r.IsValid).Select(r => r.Profile).ToList();
            if (profiles.Count == 0)
            {
                ShowError("没有可导入的有效记录，请检查输入内容。");
                return;
            }
            ResultProfiles = profiles;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowError(string message)
        {
            _previewInfo.Text = message;
            _previewInfo.ForeColor = Theme.Danger;
        }

        protected override bool OnEnterKey()
        {
            if (_textArea.ContainsFocus) return false;
            if (_importButton.Enabled) Import(_importButton, EventArgs.Empty);
            return true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Enter))
            {
                if (_importButton.Enabled) Import(_importButton, EventArgs.Empty);
                else ParseNow();
                return true;
            }
            if (keyData == (Keys.Control | Keys.O))
            {
                ChooseFile(this, EventArgs.Empty);
                return true;
            }
            if (keyData == Keys.F5)
            {
                ParseNow();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawDialogHeader(e.Graphics, Text, "按行粘贴，一次创建多台远程桌面主机", "upload");
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Icons.Draw(g, "info", new Rectangle(28, 104, 14, 14), Theme.TextFaint, 1.3f);
            TextRenderer.DrawText(g,
                "字段顺序：名称, 主机, 端口, 用户名, 密码  ·  支持逗号 / Tab / 分号 / 竖线分隔，首行表头会自动忽略",
                Theme.Font(8.1f), new Rectangle(48, 102, 924, 18), Theme.TextFaint,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using (var pen = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(pen, 0, 86, Width, 86);
        }
    }

    internal class ImportPreviewList : ListBox
    {
        private List<ImportRow> _rows = new List<ImportRow>();

        public ImportPreviewList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 44;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Font(8.5f);
            IntegralHeight = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        public void SetRows(List<ImportRow> rows)
        {
            _rows = rows ?? new List<ImportRow>();
            BeginUpdate();
            Items.Clear();
            foreach (var row in _rows) Items.Add(row);
            EndUpdate();
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.ApplyDarkScrollbars(this);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var row = Items[e.Index] as ImportRow;
            if (row == null) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var r = new Rectangle(2, e.Bounds.Y + 2, e.Bounds.Width - 6, e.Bounds.Height - 4);
            if (selected) Theme.FillRounded(g, r, 6, Theme.Surface2);
            Color color = row.IsValid ? Theme.Success : (row.Skipped ? Theme.TextFaint : Theme.Danger);
            string icon = row.IsValid ? "check" : (row.Skipped ? "link" : "warning");
            Icons.Draw(g, icon, new Rectangle(8, e.Bounds.Y + 14, 15, 15), color, 1.4f);

            string title;
            string sub;
            if (row.Profile != null)
            {
                title = row.Profile.DisplayName;
                sub = row.Profile.Endpoint + "  ·  " + (string.IsNullOrEmpty(row.Profile.Username) ? "未填写用户名" : row.Profile.Username);
            }
            else
            {
                title = "第 " + row.LineNumber + " 行";
                sub = string.IsNullOrEmpty(row.Raw) ? "无法解析" : row.Raw;
            }
            Color titleColor = row.IsValid ? Theme.Text : (row.Skipped ? Theme.TextFaint : Color.FromArgb(240, 160, 160));
            TextRenderer.DrawText(g, Theme.Ellipsize(g, title, Theme.Font(8.8f, FontStyle.Bold), e.Bounds.Width - 72),
                Theme.Font(8.8f, FontStyle.Bold), new Rectangle(30, e.Bounds.Y + 6, e.Bounds.Width - 66, 17), titleColor,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            string second = row.IsValid ? sub : (row.Skipped ? "重复主机，已跳过" : row.Error);
            Color secondColor = row.IsValid ? Theme.TextFaint : (row.Skipped ? Theme.TextFaint : Theme.Danger);
            TextRenderer.DrawText(g, Theme.Ellipsize(g, second, Theme.Font(7.5f), e.Bounds.Width - 46),
                Theme.Font(7.5f), new Rectangle(30, e.Bounds.Y + 24, e.Bounds.Width - 40, 15), secondColor,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }
}
