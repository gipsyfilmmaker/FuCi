using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>自绘的圆角按钮：支持悬停、按下、键盘 Space/Enter、焦点框与辅助功能默认动作。</summary>
    internal sealed class PillButton : Control
    {
        private bool _hover;
        private bool _pressed;
        private bool _selected;

        public PillButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            // BackColor is the surface painted outside this control's rounded face.
            // It must match the visible parent surface: Paper inside cards, Canvas when placed directly on the form.
            BackColor = Palette.Paper;
            ForeColor = Palette.Ink;
            FillColor = Palette.Paper;
            HoverFillColor = Palette.PaperSoft;
            PressedFillColor = Palette.Track;
            TextColor = Palette.Ink;
            BorderColor = Palette.Border;
            DisabledFillColor = Palette.Paper;
            DisabledTextColor = Palette.DisabledText;
            DisabledBorderColor = Palette.BorderSoft;
            SelectedFillColor = Palette.AccentSoft;
            SelectedTextColor = Palette.AccentDark;
            SelectedBorderColor = Palette.Accent;
            CornerRadius = 9f;
            BorderWidth = 1f;
        }

        public Color FillColor { get; set; }
        public Color HoverFillColor { get; set; }
        public Color PressedFillColor { get; set; }
        public Color TextColor { get; set; }
        public Color BorderColor { get; set; }
        public Color DisabledFillColor { get; set; }
        public Color DisabledTextColor { get; set; }
        public Color DisabledBorderColor { get; set; }
        public Color SelectedFillColor { get; set; }
        public Color SelectedTextColor { get; set; }
        public Color SelectedBorderColor { get; set; }
        public float CornerRadius { get; set; }
        public float BorderWidth { get; set; }

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected != value)
                {
                    _selected = value;
                    Invalidate();
                }
            }
        }

        public void PerformClick()
        {
            if (Enabled)
            {
                OnClick(EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            if (keyCode == Keys.Space || keyCode == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Space)
            {
                _pressed = true;
                Invalidate();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space && _pressed)
            {
                _pressed = false;
                Invalidate();
                if (Enabled) OnClick(EventArgs.Empty);
                e.Handled = true;
            }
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
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Focus();
                _pressed = true;
                Capture = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            bool wasPressed = _pressed;
            _pressed = false;
            Capture = false;
            Invalidate();
            if (wasPressed && Enabled && ClientRectangle.Contains(e.Location))
            {
                OnClick(EventArgs.Empty);
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _pressed)
            {
                _pressed = false;
                Invalidate();
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled) _pressed = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            _pressed = false;
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(BackColor);
            if (Width < 4 || Height < 4) return;

            Color fill;
            Color text;
            Color border;
            if (!Enabled)
            {
                fill = DisabledFillColor;
                text = DisabledTextColor;
                border = DisabledBorderColor;
            }
            else if (_selected)
            {
                fill = SelectedFillColor;
                text = SelectedTextColor;
                border = SelectedBorderColor;
                if (_pressed) fill = PaintHelper.Mix(fill, Palette.Accent, 0.12f);
                else if (_hover) fill = PaintHelper.Mix(fill, Color.White, 0.35f);
            }
            else
            {
                fill = FillColor;
                text = TextColor;
                border = BorderColor;
                if (_pressed) fill = PressedFillColor;
                else if (_hover) fill = HoverFillColor;
            }

            RectangleF bounds = new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f);
            float radius = UiScale.SF(CornerRadius);
            PaintHelper.FillRounded(graphics, bounds, radius, fill);
            if (BorderWidth > 0f)
            {
                PaintHelper.DrawRounded(graphics, bounds, radius, border, UiScale.SF(BorderWidth));
            }

            Rectangle textBounds = ClientRectangle;
            textBounds.Y += _pressed ? UiScale.S(1) : 0;
            TextRenderer.DrawText(graphics, Text, Font, textBounds, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF ring = new RectangleF(3.5f, 3.5f, Width - 7f, Height - 7f);
                using (GraphicsPath path = PaintHelper.RoundedRectangle(ring, Math.Max(1f, radius - UiScale.SF(3f))))
                using (Pen pen = new Pen(Color.FromArgb(145, text), Math.Max(1f, UiScale.SF(0.9f))))
                {
                    pen.DashStyle = DashStyle.Dot;
                    graphics.DrawPath(pen, path);
                }
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new PillButtonAccessibleObject(this);
        }

        private sealed class PillButtonAccessibleObject : ControlAccessibleObject
        {
            private readonly PillButton _owner;

            public PillButtonAccessibleObject(PillButton owner) : base(owner)
            {
                _owner = owner;
            }

            public override string DefaultAction
            {
                get { return "按下"; }
            }

            public override void DoDefaultAction()
            {
                _owner.PerformClick();
            }

            public override AccessibleRole Role
            {
                get { return AccessibleRole.PushButton; }
            }

            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates state = base.State;
                    if (!_owner.Enabled) state |= AccessibleStates.Unavailable;
                    return state;
                }
            }
        }
    }
}
