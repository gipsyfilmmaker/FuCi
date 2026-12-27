using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>
    /// 带标题、当前值和口径说明的数值滑杆。支持鼠标拖动/点按、方向键、Home/End、PageUp/PageDown。
    /// 自绘让三枚旋钮和整张纸面的视觉一致，同时保留键盘与辅助功能角色。
    /// </summary>
    internal sealed class ParameterSlider : Control
    {
        private int _minimum;
        private int _maximum = 100;
        private int _step = 1;
        private int _value;
        private bool _dragging;
        private bool _hover;
        private string _title = string.Empty;
        private string _unit = string.Empty;
        private string _hint = string.Empty;
        private bool _compact;

        public event EventHandler ValueChanged;

        public ParameterSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Palette.Paper;
        }

        public string Title
        {
            get { return _title; }
            set
            {
                _title = value ?? string.Empty;
                AccessibleName = _title;
                Invalidate();
            }
        }

        /// <summary>矮窗口下压缩纵向留白，字号与可点击范围不变。</summary>
        public bool Compact
        {
            get { return _compact; }
            set
            {
                if (_compact != value)
                {
                    _compact = value;
                    Invalidate();
                }
            }
        }

        public string Unit
        {
            get { return _unit; }
            set { _unit = value ?? string.Empty; UpdateAccessibleDescription(); Invalidate(); }
        }

        public string Hint
        {
            get { return _hint; }
            set { _hint = value ?? string.Empty; UpdateAccessibleDescription(); Invalidate(); }
        }

        public int Minimum
        {
            get { return _minimum; }
            set
            {
                _minimum = value;
                if (_maximum < _minimum) _maximum = _minimum;
                Value = _value;
                UpdateAccessibleDescription();
                Invalidate();
            }
        }

        public int Maximum
        {
            get { return _maximum; }
            set
            {
                _maximum = value;
                if (_minimum > _maximum) _minimum = _maximum;
                Value = _value;
                UpdateAccessibleDescription();
                Invalidate();
            }
        }

        public int Step
        {
            get { return _step; }
            set
            {
                _step = Math.Max(1, value);
                Value = _value;
            }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int normalized = value;
                if (normalized < _minimum) normalized = _minimum;
                if (normalized > _maximum) normalized = _maximum;
                if (_step > 1)
                {
                    int steps = (int)Math.Round((normalized - _minimum) / (double)_step);
                    normalized = _minimum + steps * _step;
                    if (normalized > _maximum) normalized = _minimum + ((_maximum - _minimum) / _step) * _step;
                }

                if (_value != normalized)
                {
                    _value = normalized;
                    UpdateAccessibleDescription();
                    Invalidate();
                    EventHandler handler = ValueChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        private void UpdateAccessibleDescription()
        {
            AccessibleDescription = string.Format(CultureInfo.InvariantCulture,
                "{0}。范围 {1} 到 {2} {3}，当前 {4}。{5}",
                _title, _minimum, _maximum, _unit, _value, _hint);
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new SliderAccessibleObject(this);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            if (keyCode == Keys.Left || keyCode == Keys.Right || keyCode == Keys.Up || keyCode == Keys.Down
                || keyCode == Keys.PageUp || keyCode == Keys.PageDown || keyCode == Keys.Home || keyCode == Keys.End)
            {
                return true;
            }

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = e.Shift ? Math.Max(_step, _step * 10) : _step;
            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Down:
                    Value -= step;
                    e.Handled = true;
                    break;
                case Keys.Right:
                case Keys.Up:
                    Value += step;
                    e.Handled = true;
                    break;
                case Keys.PageDown:
                    Value -= Math.Max(_step, (_maximum - _minimum) / 10);
                    e.Handled = true;
                    break;
                case Keys.PageUp:
                    Value += Math.Max(_step, (_maximum - _minimum) / 10);
                    e.Handled = true;
                    break;
                case Keys.Home:
                    Value = _minimum;
                    e.Handled = true;
                    break;
                case Keys.End:
                    Value = _maximum;
                    e.Handled = true;
                    break;
            }

            if (!e.Handled) base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            if (e.Y < UiScale.S(_compact ? 20 : 23)) return;
            _dragging = true;
            Capture = true;
            SetFromMouse(e.X);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) SetFromMouse(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _dragging)
            {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) _dragging = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Focused)
            {
                int direction = e.Delta > 0 ? 1 : -1;
                Value += direction * _step * (ModifierKeys.HasFlag(Keys.Shift) ? 10 : 1);
            }
            base.OnMouseWheel(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            _dragging = false;
            Invalidate();
        }

        private void SetFromMouse(int mouseX)
        {
            int trackLeft = UiScale.S(9);
            int trackRight = Width - UiScale.S(9);
            if (trackRight <= trackLeft) return;
            double ratio = (mouseX - trackLeft) / (double)(trackRight - trackLeft);
            if (ratio < 0d) ratio = 0d;
            if (ratio > 1d) ratio = 1d;
            int raw = _minimum + (int)Math.Round(ratio * (_maximum - _minimum));
            Value = raw;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            graphics.Clear(BackColor);
            if (Width < UiScale.S(24) || Height < UiScale.S(24)) return;

            // 标题
            Rectangle titleBounds = new Rectangle(0, UiScale.S(0), Width - UiScale.S(80), UiScale.S(22));
            TextRenderer.DrawText(graphics, _title, UiFonts.Ui(9.5f, FontStyle.Bold), titleBounds, Palette.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            // 大号数字 + 小号单位，靠右对齐。
            string valueText = _value.ToString("0", CultureInfo.InvariantCulture);
            Font numberFont = UiFonts.Number(17f, FontStyle.Bold);
            Font unitFont = UiFonts.Ui(9f, FontStyle.Regular);
            Size numberSize = TextRenderer.MeasureText(graphics, valueText, numberFont, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Size unitSize = TextRenderer.MeasureText(graphics, _unit, unitFont, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int gap = UiScale.S(4);
            int unitX = Width - unitSize.Width;
            int numberX = unitX - gap - numberSize.Width;
            TextRenderer.DrawText(graphics, valueText, numberFont,
                new Rectangle(numberX, UiScale.S(-4), numberSize.Width + UiScale.S(2), UiScale.S(30)), Palette.AccentDark,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(graphics, _unit, unitFont,
                new Rectangle(unitX, UiScale.S(8), unitSize.Width + UiScale.S(1), UiScale.S(20)), Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            // 滑轨
            int trackLeft = UiScale.S(9);
            int trackRight = Width - UiScale.S(9);
            int centerY = UiScale.S(_compact ? 32 : 37);
            int trackHeight = UiScale.S(6);
            double ratio = (_maximum == _minimum) ? 0d : (_value - _minimum) / (double)(_maximum - _minimum);
            float knobX = trackLeft + (float)((trackRight - trackLeft) * ratio);
            RectangleF wholeTrack = new RectangleF(trackLeft, centerY - trackHeight / 2f, trackRight - trackLeft, trackHeight);
            PaintHelper.FillRounded(graphics, wholeTrack, trackHeight / 2f, Palette.Track);
            if (knobX > trackLeft + 0.5f)
            {
                RectangleF activeTrack = new RectangleF(trackLeft, centerY - trackHeight / 2f, knobX - trackLeft, trackHeight);
                PaintHelper.FillRounded(graphics, activeTrack, trackHeight / 2f, Palette.Accent);
            }

            // 悬停或聚焦时的暖色光晕。
            if (_hover || Focused || _dragging)
            {
                float haloRadius = UiScale.SF(_compact ? 12f : 13f);
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(Focused ? 38 : 24, Palette.Accent)))
                {
                    graphics.FillEllipse(halo, knobX - haloRadius, centerY - haloRadius, haloRadius * 2f, haloRadius * 2f);
                }
            }

            float radius = UiScale.SF(_dragging ? 8.6f : 8f);
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(28, 31, 45, 42)))
            {
                graphics.FillEllipse(shadow, knobX - radius, centerY - radius + UiScale.SF(1.5f), radius * 2f, radius * 2f);
            }

            using (SolidBrush knobFill = new SolidBrush(Palette.Paper))
            using (Pen knobBorder = new Pen(Palette.Accent, UiScale.SF(2.2f)))
            using (SolidBrush dot = new SolidBrush(Palette.Accent))
            {
                graphics.FillEllipse(knobFill, knobX - radius, centerY - radius, radius * 2f, radius * 2f);
                graphics.DrawEllipse(knobBorder, knobX - radius, centerY - radius, radius * 2f, radius * 2f);
                float dotRadius = UiScale.SF(2.3f);
                graphics.FillEllipse(dot, knobX - dotRadius, centerY - dotRadius, dotRadius * 2f, dotRadius * 2f);
            }

            if (Focused && ShowFocusCues)
            {
                using (Pen focusPen = new Pen(Color.FromArgb(85, Palette.AccentDark), UiScale.SF(1f)))
                {
                    focusPen.DashStyle = DashStyle.Dot;
                    graphics.DrawEllipse(focusPen, knobX - radius - UiScale.SF(3f), centerY - radius - UiScale.SF(3f),
                        radius * 2f + UiScale.SF(6f), radius * 2f + UiScale.SF(6f));
                }
            }

            // 口径说明
            Rectangle hintBounds = new Rectangle(0, UiScale.S(_compact ? 47 : 55), Width, UiScale.S(19));
            TextRenderer.DrawText(graphics, _hint, UiFonts.Ui(8.5f, FontStyle.Regular), hintBounds, Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private sealed class SliderAccessibleObject : ControlAccessibleObject
        {
            private readonly ParameterSlider _owner;

            public SliderAccessibleObject(ParameterSlider owner) : base(owner)
            {
                _owner = owner;
            }

            public override AccessibleRole Role
            {
                get { return AccessibleRole.Slider; }
            }

            public override string Value
            {
                get { return _owner.Value.ToString(CultureInfo.InvariantCulture); }
                set
                {
                    int parsed;
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                    {
                        _owner.Value = parsed;
                    }
                }
            }
        }
    }
}
