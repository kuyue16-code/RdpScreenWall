using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RdpScreenWall
{
    internal enum ButtonVariant
    {
        Primary,
        Secondary,
        Ghost,
        Danger
    }

    internal class FlatButton : Control
    {
        private ButtonVariant _variant = ButtonVariant.Secondary;
        private bool _hover;
        private bool _pressed;
        private string _iconKind;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Font(9f);
            Height = 36;
            Width = 108;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.FixedHeight, false);
        }

        public ButtonVariant Variant
        {
            get { return _variant; }
            set { _variant = value; Invalidate(); }
        }

        public string IconKind
        {
            get { return _iconKind; }
            set { _iconKind = value; Invalidate(); }
        }

        public int IconSize { get; set; } = 16;

        public int CornerRadius { get; set; } = 9;

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Focus();
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                _pressed = true;
                Invalidate();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                _pressed = false;
                Invalidate();
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color fill, border, text;
            if (!Enabled)
            {
                fill = _variant == ButtonVariant.Ghost ? Color.Transparent : Theme.Surface2;
                border = Theme.BorderSoft;
                text = Theme.TextFaint;
            }
            else
            {
                switch (_variant)
                {
                    case ButtonVariant.Primary:
                        fill = _pressed ? Theme.AccentPressed : (_hover ? Theme.AccentHover : Theme.Accent);
                        border = Color.Transparent;
                        text = Color.FromArgb(4, 18, 23);
                        break;
                    case ButtonVariant.Danger:
                        fill = _pressed ? Color.FromArgb(185, 45, 55) : (_hover ? Color.FromArgb(238, 78, 88) : Theme.DangerStrong);
                        border = Color.Transparent;
                        text = Color.White;
                        break;
                    case ButtonVariant.Ghost:
                        fill = _pressed ? Theme.Surface3 : (_hover ? Theme.SurfaceHover : Color.Transparent);
                        border = Color.Transparent;
                        text = _hover ? Theme.Text : Theme.TextDim;
                        break;
                    default:
                        fill = _pressed ? Theme.Surface3 : (_hover ? Theme.Surface2 : Theme.Surface);
                        border = _hover ? Color.FromArgb(46, 62, 80) : Theme.Border;
                        text = Theme.Text;
                        break;
                }
            }

            var rect = new Rectangle(0, 0, Width, Height);
            if (fill.A > 0)
                Theme.FillRounded(g, rect, CornerRadius, fill);
            if (border.A > 0)
                Theme.DrawRoundedBorder(g, rect, CornerRadius, border);

            if (Focused && Enabled)
            {
                var focusRect = new Rectangle(3, 3, Width - 7, Height - 7);
                using (var pen = new Pen(Color.FromArgb(120, Theme.Accent), 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    using (var path = Theme.RoundedRect(focusRect, Math.Max(2, CornerRadius - 3)))
                        g.DrawPath(pen, path);
                }
            }

            int iconW = string.IsNullOrEmpty(IconKind) ? 0 : IconSize;
            int gap = iconW > 0 && !string.IsNullOrEmpty(Text) ? 8 : 0;
            Size textSize = string.IsNullOrEmpty(Text) ? Size.Empty : TextRenderer.MeasureText(Text, Font);
            int contentW = iconW + gap + textSize.Width;
            int startX = (Width - contentW) / 2;
            if (iconW > 0)
            {
                var iconRect = new Rectangle(startX, (Height - IconSize) / 2, IconSize, IconSize);
                Icons.Draw(g, IconKind, iconRect, text);
            }
            if (!string.IsNullOrEmpty(Text))
            {
                int tx = startX + iconW + gap;
                int ty = (Height - textSize.Height) / 2;
                TextRenderer.DrawText(g, Text, Font, new Rectangle(tx, ty, textSize.Width + 2, textSize.Height), text,
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }
    }

    internal class IconButton : Control
    {
        private bool _hover;
        private bool _pressed;
        private bool _selected;
        private string _iconKind;

        public IconButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(32, 32);
            TabStop = false;
        }

        public string IconKind
        {
            get { return _iconKind; }
            set { _iconKind = value; Invalidate(); }
        }

        public int IconSize { get; set; } = 16;
        public Color IconColor { get; set; } = Theme.TextDim;
        public Color HoverIconColor { get; set; } = Theme.Text;
        public Color HoverFill { get; set; } = Theme.SurfaceHover;
        public Color SelectedFill { get; set; } = Theme.AccentSoft;
        public Color SelectedIconColor { get; set; } = Theme.Accent;
        public int CornerRadius { get; set; } = 7;
        public bool ShowBorder { get; set; }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = Color.Transparent;
            if (_selected) fill = SelectedFill;
            else if (_hover && Enabled) fill = _pressed ? Theme.Surface3 : HoverFill;
            if (fill.A > 0)
                Theme.FillRounded(g, new Rectangle(0, 0, Width, Height), CornerRadius, fill);
            if (ShowBorder)
                Theme.DrawRoundedBorder(g, new Rectangle(0, 0, Width, Height), CornerRadius,
                    _hover ? Theme.Border : Theme.BorderSoft);
            Color c = !Enabled ? Theme.TextFaint : (_selected ? SelectedIconColor : (_hover ? HoverIconColor : IconColor));
            Icons.Draw(g, IconKind, new Rectangle((Width - IconSize) / 2, (Height - IconSize) / 2, IconSize, IconSize), c);
        }
    }

    internal class SegmentedControl : Control
    {
        private readonly List<string> _items = new List<string>();
        private int _selectedIndex;
        private int _hoverIndex = -1;

        public SegmentedControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Font(9f);
            Height = 34;
            Width = 140;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public event EventHandler SelectedIndexChanged;

        public void SetItems(params string[] items)
        {
            _items.Clear();
            _items.AddRange(items);
            if (_selectedIndex >= _items.Count) _selectedIndex = 0;
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int v = Math.Max(0, Math.Min(_items.Count - 1, value));
                if (v != _selectedIndex)
                {
                    _selectedIndex = v;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        public string SelectedItem
        {
            get { return _items.Count == 0 ? string.Empty : _items[_selectedIndex]; }
        }

        private int HitTest(int x)
        {
            if (_items.Count == 0) return -1;
            int index = x / Math.Max(1, Width / _items.Count);
            return Math.Max(0, Math.Min(_items.Count - 1, index));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.X);
            if (h != _hoverIndex)
            {
                _hoverIndex = h;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int h = HitTest(e.X);
                if (h >= 0) SelectedIndex = h;
                Focus();
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left && _selectedIndex > 0) SelectedIndex--;
            else if (e.KeyCode == Keys.Right && _selectedIndex < _items.Count - 1) SelectedIndex++;
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var outer = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, outer, 9, Theme.Surface);
            Theme.DrawRoundedBorder(g, outer, 9, Theme.Border);
            if (_items.Count == 0) return;
            float itemW = (float)Width / _items.Count;
            for (int i = 0; i < _items.Count; i++)
            {
                var r = new RectangleF(3 + i * itemW, 3, itemW - 6, Height - 6);
                bool selected = i == _selectedIndex;
                if (selected)
                {
                    Theme.FillRounded(g, r, 7, Theme.Accent);
                }
                else if (i == _hoverIndex)
                {
                    Theme.FillRounded(g, r, 7, Theme.Surface2);
                }
                Color c = selected ? Color.FromArgb(4, 18, 23) : (i == _hoverIndex ? Theme.Text : Theme.TextDim);
                var textRect = Rectangle.Round(r);
                TextRenderer.DrawText(g, _items[i], selected ? Theme.Font(9f, FontStyle.Bold) : Font, textRect, c,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            if (Focused)
                Theme.DrawRoundedBorder(g, outer, 9, Color.FromArgb(100, Theme.Accent));
        }
    }

    internal class NumberStepper : Control
    {
        private int _value = 4;
        private int _min = 1;
        private int _max = 20;
        private int _hoverZone;
        private int _pressedZone;
        private int _repeatZone;
        private readonly Timer _repeatTimer;

        public NumberStepper()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Height = 34;
            Width = 108;
            Font = Theme.Font(9.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            TabStop = true;
            _repeatTimer = new Timer { Interval = 320 };
            _repeatTimer.Tick += delegate
            {
                _repeatTimer.Interval = 85;
                if (_repeatZone == 1) Value--;
                else if (_repeatZone == 2) Value++;
                else _repeatTimer.Stop();
            };
        }

        public event EventHandler ValueChanged;

        public int Minimum { get { return _min; } set { _min = value; if (_value < _min) Value = _min; } }
        public int Maximum { get { return _max; } set { _max = value; if (_value > _max) Value = _max; } }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(_min, Math.Min(_max, value));
                if (_value != v)
                {
                    _value = v;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        private int HitTest(int x)
        {
            if (x < 34) return 1;
            if (x > Width - 34) return 2;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int z = HitTest(e.X);
            if (z != _hoverZone) { _hoverZone = z; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverZone = 0; _pressedZone = 0; Invalidate(); base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                _pressedZone = HitTest(e.X);
                if (_pressedZone == 1) Value--;
                else if (_pressedZone == 2) Value++;
                _repeatZone = _pressedZone;
                if (_repeatZone == 1 || _repeatZone == 2)
                {
                    _repeatTimer.Interval = 320;
                    _repeatTimer.Start();
                }
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressedZone = 0;
            _repeatZone = 0;
            _repeatTimer.Stop();
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (e.Delta > 0) Value++;
            else if (e.Delta < 0) Value--;
            base.OnMouseWheel(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) { Value++; e.Handled = true; }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) { Value--; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var outer = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, outer, 9, Theme.Surface);
            Theme.DrawRoundedBorder(g, outer, 9, Theme.Border);
            if (_hoverZone == 1 || _pressedZone == 1)
                Theme.FillRounded(g, new Rectangle(2, 2, 30, Height - 4), 7, _pressedZone == 1 ? Theme.Surface3 : Theme.SurfaceHover);
            if (_hoverZone == 2 || _pressedZone == 2)
                Theme.FillRounded(g, new Rectangle(Width - 32, 2, 30, Height - 4), 7, _pressedZone == 2 ? Theme.Surface3 : Theme.SurfaceHover);
            Icons.Draw(g, "minus", new Rectangle(9, (Height - 13) / 2, 13, 13), _value > _min ? Theme.TextDim : Theme.TextFaint, 1.6f);
            Icons.Draw(g, "plus", new Rectangle(Width - 22, (Height - 13) / 2, 13, 13), _value < _max ? Theme.TextDim : Theme.TextFaint, 1.6f);
            TextRenderer.DrawText(g, _value.ToString(), Font, new Rectangle(32, 0, Width - 64, Height), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Focused)
                Theme.DrawRoundedBorder(g, outer, 9, Color.FromArgb(110, Theme.Accent));
        }
    }

    internal class SearchBox : Panel
    {
        private readonly TextBox _text;
        private bool _focused;
        private bool _clearHover;

        public SearchBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 38;
            _text = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Font(9f),
                TabStop = true
            };
            _text.HandleCreated += delegate { Native.SetCueBanner(_text, "搜索主机或 IP 地址"); };
            _text.TextChanged += delegate { Invalidate(); if (SearchTextChanged != null) SearchTextChanged(this, EventArgs.Empty); };
            _text.GotFocus += delegate { _focused = true; Invalidate(); };
            _text.LostFocus += delegate { _focused = false; Invalidate(); };
            _text.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape && _text.Text.Length > 0)
                {
                    _text.Clear();
                    e.Handled = true;
                }
            };
            Controls.Add(_text);
        }

        public event EventHandler SearchTextChanged;

        public string SearchText
        {
            get { return _text.Text; }
            set { _text.Text = value ?? string.Empty; }
        }

        public TextBox InnerTextBox { get { return _text; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.SetCueBanner(_text, "搜索主机或 IP 地址");
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutText();
        }

        private void LayoutText()
        {
            if (_text == null) return;
            int h = TextRenderer.MeasureText("Ag", _text.Font).Height;
            int top = Math.Max(1, (Height - h) / 2 - 1);
            int right = 32;
            _text.SetBounds(34, top, Math.Max(10, Width - 34 - right), h + 4);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, rect, 9, Theme.Surface);
            Theme.DrawRoundedBorder(g, rect, 9, _focused ? Color.FromArgb(120, Theme.Accent) : Theme.Border);
            Icons.Draw(g, "search", new Rectangle(12, (Height - 15) / 2, 15, 15), _focused ? Theme.Accent : Theme.TextFaint, 1.5f);
            if (_text.TextLength > 0)
            {
                var clear = new Rectangle(Width - 28, (Height - 20) / 2, 20, 20);
                if (_clearHover) Theme.FillRounded(g, clear, 6, Theme.Surface2);
                Icons.Draw(g, "close", new Rectangle(clear.X + 5, clear.Y + 5, 10, 10), _clearHover ? Theme.Text : Theme.TextFaint, 1.4f);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hover = _text.TextLength > 0 && e.X >= Width - 30 && e.X <= Width - 8;
            if (hover != _clearHover) { _clearHover = hover; Invalidate(); }
            Cursor = hover ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _clearHover = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.X >= Width - 30 && _text.TextLength > 0)
            {
                _text.Clear();
                _text.Focus();
                return;
            }
            _text.Focus();
            base.OnMouseDown(e);
        }
    }

    internal class InputBox : Panel
    {
        private readonly TextBox _text;
        private bool _focused;
        private bool _reveal;
        private bool _revealHover;
        private bool _hasError;

        public InputBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 42;
            _text = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Font(9.5f),
                TabStop = true
            };
            _text.HandleCreated += delegate
            {
                if (!string.IsNullOrEmpty(Placeholder)) Native.SetCueBanner(_text, Placeholder);
            };
            _text.TextChanged += delegate { if (TextChanged2 != null) TextChanged2(this, EventArgs.Empty); };
            _text.GotFocus += delegate { _focused = true; Invalidate(); };
            _text.LostFocus += delegate { _focused = false; Invalidate(); };
            Controls.Add(_text);
        }

        public event EventHandler TextChanged2;

        public new string Text
        {
            get { return _text.Text; }
            set { _text.Text = value ?? string.Empty; }
        }

        public string Placeholder { get; set; }
        public int MaxLength
        {
            get { return _text.MaxLength; }
            set { _text.MaxLength = value; }
        }

        public bool PasswordMode
        {
            get { return _text.UseSystemPasswordChar; }
            set
            {
                _text.UseSystemPasswordChar = value;
                LayoutText();
                Invalidate();
            }
        }

        private bool _showRevealButton;
        public bool ShowRevealButton
        {
            get { return _showRevealButton; }
            set
            {
                _showRevealButton = value;
                LayoutText();
                Invalidate();
            }
        }
        public bool ReadOnly
        {
            get { return _text.ReadOnly; }
            set { _text.ReadOnly = value; }
        }

        public bool HasError
        {
            get { return _hasError; }
            set { _hasError = value; Invalidate(); }
        }

        public TextBox InnerTextBox { get { return _text; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!string.IsNullOrEmpty(Placeholder)) Native.SetCueBanner(_text, Placeholder);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutText();
        }

        private void LayoutText()
        {
            if (_text == null) return;
            int h = TextRenderer.MeasureText("Ag", _text.Font).Height;
            int right = ShowRevealButton && PasswordMode ? 38 : 12;
            int top = Math.Max(1, (Height - h) / 2 - 1);
            _text.SetBounds(12, top, Math.Max(10, Width - 12 - right), h + 4);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, rect, 9, Theme.Surface);
            Color border = _hasError ? Theme.Danger : (_focused ? Color.FromArgb(145, Theme.Accent) : Theme.Border);
            Theme.DrawRoundedBorder(g, rect, 9, border);
            if (ShowRevealButton && PasswordMode)
            {
                var iconRect = new Rectangle(Width - 31, (Height - 17) / 2, 17, 17);
                if (_revealHover) Theme.FillRounded(g, new Rectangle(Width - 35, (Height - 27) / 2, 27, 27), 6, Theme.Surface2);
                Icons.Draw(g, _reveal ? "eye-off" : "eye", iconRect, _revealHover ? Theme.Text : Theme.TextFaint, 1.45f);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hover = ShowRevealButton && PasswordMode && e.X >= Width - 36;
            if (hover != _revealHover) { _revealHover = hover; Invalidate(); }
            Cursor = hover ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _revealHover = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && ShowRevealButton && PasswordMode && e.X >= Width - 36)
            {
                _reveal = !_reveal;
                _text.UseSystemPasswordChar = !_reveal;
                _text.Focus();
                Invalidate();
                return;
            }
            _text.Focus();
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            _text.Focus();
            base.OnGotFocus(e);
        }
    }

    internal class TextAreaBox : Panel
    {
        private readonly TextBox _text;

        public TextAreaBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            _text = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Font(9.5f),
                Multiline = true,
                AcceptsTab = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Vertical,
                TabStop = true
            };
            _text.HandleCreated += delegate
            {
                Native.SetCueBanner(_text, "每行粘贴：名称, 主机, 端口, 用户名, 密码");
            };
            _text.TextChanged += delegate { if (TextChanged2 != null) TextChanged2(this, EventArgs.Empty); };
            _text.GotFocus += delegate { Invalidate(); };
            _text.LostFocus += delegate { Invalidate(); };
            Controls.Add(_text);
        }

        public event EventHandler TextChanged2;

        public new string Text
        {
            get { return _text.Text; }
            set { _text.Text = value ?? string.Empty; }
        }

        public TextBox InnerTextBox { get { return _text; } }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_text != null)
                _text.SetBounds(12, 10, Math.Max(10, Width - 24), Math.Max(10, Height - 20));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, rect, 10, Theme.Surface);
            Theme.DrawRoundedBorder(g, rect, 10, _text.Focused ? Color.FromArgb(145, Theme.Accent) : Theme.Border);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _text.Focus();
            base.OnMouseDown(e);
        }
    }

    internal class ChoiceBox : Control
    {
        private readonly List<string> _items = new List<string>();
        private int _selectedIndex;
        private bool _hover;
        private bool _open;
        private ContextMenuStrip _activeMenu;

        public ChoiceBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Font(9f);
            Height = 36;
            Width = 220;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public event EventHandler SelectedIndexChanged;

        public void SetItems(params string[] items)
        {
            _items.Clear();
            _items.AddRange(items);
            if (_selectedIndex >= _items.Count) _selectedIndex = 0;
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = Math.Max(0, Math.Min(_items.Count - 1, value));
                if (next == _selectedIndex) return;
                _selectedIndex = next;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public string SelectedItem
        {
            get { return _items.Count == 0 ? string.Empty : _items[_selectedIndex]; }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _items.Count == 0) return;
            Focus();
            ShowChoices();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { SelectedIndex++; e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { SelectedIndex--; e.Handled = true; }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { ShowChoices(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        private void ShowChoices()
        {
            if (_open) return;
            _open = true;
            if (_activeMenu != null)
            {
                try { _activeMenu.Dispose(); } catch { }
                _activeMenu = null;
            }
            var menu = DarkMenu.Create();
            _activeMenu = menu;
            menu.MinimumSize = new Size(Width, 0);
            for (int i = 0; i < _items.Count; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem(_items[i])
                {
                    Checked = i == _selectedIndex,
                    CheckOnClick = false,
                    ForeColor = Theme.Text,
                    Padding = new Padding(2, 3, 12, 3)
                };
                item.Click += delegate
                {
                    SelectedIndex = index;
                };
                menu.Items.Add(item);
            }
            // Do not dispose the menu from its own Closed event: WinForms still
            // processes the close/click messages after this event. It is safely
            // disposed when the next menu opens or when the control is disposed.
            menu.Closed += delegate { _open = false; };
            menu.Show(this, new Point(0, Height + 4));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _activeMenu != null)
            {
                try { _activeMenu.Dispose(); } catch { }
                _activeMenu = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var rect = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, rect, 8, _hover ? Theme.Surface2 : Theme.Surface);
            Theme.DrawRoundedBorder(g, rect, 8, Focused ? Color.FromArgb(130, Theme.Accent) : Theme.Border);
            TextRenderer.DrawText(g, SelectedItem, Font, new Rectangle(12, 0, Width - 38, Height), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            Icons.Draw(g, "chevron-down", new Rectangle(Width - 25, (Height - 14) / 2, 14, 14), Theme.TextDim, 1.5f);
        }
    }

    internal class ModernCheckBox : Control
    {
        private bool _checked;
        private bool _hover;

        public ModernCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Font(8.5f);
            ForeColor = Theme.TextDim;
            Height = 22;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public Color CheckColor { get; set; } = Theme.Accent;

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { Focus(); Checked = !Checked; }
            base.OnMouseDown(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(0, (Height - 16) / 2, 16, 16);
            Theme.FillRounded(g, box, 4, _checked ? CheckColor : (_hover ? Theme.Surface2 : Theme.Surface));
            Theme.DrawRoundedBorder(g, box, 4, _checked ? CheckColor : (_hover ? Theme.Border : Theme.BorderSoft));
            if (_checked)
                Icons.Draw(g, "check", new Rectangle(2, (Height - 12) / 2, 12, 12), Color.FromArgb(4, 18, 23), 2f);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(24, 0, Math.Max(0, Width - 24), Height),
                _hover ? Theme.Text : ForeColor,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (Focused)
                Theme.DrawRoundedBorder(g, new Rectangle(0, 1, Width - 1, Height - 3), 4, Color.FromArgb(100, Theme.Accent));
        }
    }

    internal class BrandHeader : Control
    {
        public BrandHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 76;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var logo = new Rectangle(17, 19, 36, 36);
            Theme.FillRounded(g, logo, 10, Theme.AccentSoft);
            Theme.DrawRoundedBorder(g, logo, 10, Color.FromArgb(52, 125, 143));
            using (var pen = new Pen(Theme.Accent, 1.6f))
            {
                g.DrawRectangle(pen, 24, 26, 9, 7);
                g.DrawRectangle(pen, 36, 26, 9, 7);
                g.DrawRectangle(pen, 24, 36, 9, 7);
                g.DrawRectangle(pen, 36, 36, 9, 7);
            }
            TextRenderer.DrawText(g, "RDP 屏幕墙", Theme.Font(13.5f, FontStyle.Bold), new Rectangle(64, 18, 190, 26), Theme.Text,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            Size titleSize = TextRenderer.MeasureText("RDP 屏幕墙", Theme.Font(13.5f, FontStyle.Bold),
                new Size(190, 26), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, AppInfo.DisplayVersion, Theme.Font(8f, FontStyle.Bold),
                new Rectangle(64 + titleSize.Width + 8, 25, 80, 16), Theme.TextFaint,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "REMOTE DESKTOP WALL", Theme.Font(7f, FontStyle.Bold), new Rectangle(65, 44, 190, 16), Theme.TextFaint,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    internal class SectionHeader : Control
    {
        private string _title = "主机列表";
        private int _count;

        public SectionHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 34;
        }

        public string Title { get { return _title; } set { _title = value; Invalidate(); } }
        public int Count { get { return _count; } set { _count = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            TextRenderer.DrawText(g, _title, Theme.Font(9f, FontStyle.Bold), new Rectangle(17, 4, 140, 24), Theme.TextDim,
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            string c = _count.ToString();
            var size = TextRenderer.MeasureText(c, Theme.Font(8f, FontStyle.Bold));
            var pill = new Rectangle(Width - size.Width - 30, 8, size.Width + 18, 19);
            Theme.FillRounded(g, pill, 9, Theme.Surface2);
            TextRenderer.DrawText(g, c, Theme.Font(8f, FontStyle.Bold), pill, Theme.TextFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
