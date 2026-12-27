using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>图片样式选择卡：上面是当前诗的真实缩略图，下面是样式名；点选后高亮。</summary>
    internal sealed class PosterStyleTile : Control
    {
        private Bitmap _thumbnail;
        private string _themeName = string.Empty;
        private bool _selected;
        private bool _hover;
        private bool _pressed;

        public PosterStyleTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Palette.Paper;
        }

        public string ThemeName
        {
            get { return _themeName; }
            set
            {
                _themeName = value ?? string.Empty;
                AccessibleName = "样式：" + _themeName;
                Invalidate();
            }
        }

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

        public void SetThumbnail(Bitmap thumbnail, string accessibleDescription)
        {
            _thumbnail = thumbnail;
            AccessibleDescription = accessibleDescription;
            Invalidate();
        }

        public void PerformClick()
        {
            if (Enabled) OnClick(EventArgs.Empty);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            return code == Keys.Space || code == Keys.Enter || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) { _pressed = true; Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { PerformClick(); e.Handled = true; }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space && _pressed)
            {
                _pressed = false;
                Invalidate();
                PerformClick();
                e.Handled = true;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }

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
            bool fire = _pressed && ClientRectangle.Contains(e.Location);
            _pressed = false;
            Capture = false;
            Invalidate();
            if (fire && Enabled) OnClick(EventArgs.Empty);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) _pressed = false;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _pressed = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }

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
            if (Width < 20 || Height < 20) return;

            float radius = UiScale.SF(10f);
            RectangleF bounds = new RectangleF(0.9f, 0.9f, Width - 1.8f, Height - 1.8f);
            Color fill;
            Color border;
            Color textColor;
            if (!Enabled)
            {
                fill = Palette.PaperSoft;
                border = Palette.BorderSoft;
                textColor = Palette.DisabledText;
            }
            else if (_selected)
            {
                fill = _pressed ? PaintHelper.Mix(Palette.AccentSoft, Palette.Accent, 0.10f) : Palette.AccentSoft;
                border = Palette.Accent;
                textColor = Palette.AccentDark;
            }
            else
            {
                fill = _pressed ? Palette.PaperSoft : (_hover ? Color.FromArgb(252, 247, 237) : Palette.Paper);
                border = _hover ? Palette.Gold : Palette.BorderSoft;
                textColor = Palette.Ink;
            }

            PaintHelper.FillRounded(graphics, bounds, radius, fill);
            PaintHelper.DrawRounded(graphics, bounds, radius, border, _selected ? UiScale.SF(2f) : UiScale.SF(1f));

            int captionHeight = UiScale.S(28);
            int topPad = UiScale.S(6);
            int bottomPad = UiScale.S(3);
            int maxThumbHeight = Height - topPad - captionHeight - bottomPad;
            int maxThumbWidth = Width - UiScale.S(20);
            if (_thumbnail != null && maxThumbHeight > 8 && maxThumbWidth > 8)
            {
                float aspect = _thumbnail.Width / (float)_thumbnail.Height;
                int thumbHeight = Math.Min(maxThumbHeight, (int)Math.Round(maxThumbWidth / aspect));
                int thumbWidth = (int)Math.Round(thumbHeight * aspect);
                if (thumbWidth > maxThumbWidth)
                {
                    thumbWidth = maxThumbWidth;
                    thumbHeight = (int)Math.Round(thumbWidth / aspect);
                }

                int tx = (Width - thumbWidth) / 2;
                int ty = topPad;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                RectangleF thumbRect = new RectangleF(tx, ty, thumbWidth, thumbHeight);
                using (GraphicsPath clip = PaintHelper.RoundedRectangle(thumbRect, UiScale.SF(3f)))
                {
                    using (Region old = graphics.Clip)
                    {
                        graphics.SetClip(clip, CombineMode.Replace);
                        graphics.DrawImage(_thumbnail, thumbRect);
                        graphics.Clip = old;
                    }
                }

                PaintHelper.DrawRounded(graphics, thumbRect, UiScale.SF(3f), Color.FromArgb(45, 31, 45, 42), 1f);
            }

            Rectangle captionRect = new Rectangle(UiScale.S(2), Height - captionHeight - bottomPad, Width - UiScale.S(4), captionHeight);
            TextRenderer.DrawText(graphics, _themeName, UiFonts.Ui(9.2f, FontStyle.Bold), captionRect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF ring = new RectangleF(UiScale.S(3), UiScale.S(3), Width - UiScale.S(6), Height - UiScale.S(6));
                using (GraphicsPath p = PaintHelper.RoundedRectangle(ring, radius - UiScale.SF(2f)))
                using (Pen pen = new Pen(Color.FromArgb(140, Palette.Ink), Math.Max(1f, UiScale.SF(0.9f))))
                {
                    pen.DashStyle = DashStyle.Dot;
                    graphics.DrawPath(pen, p);
                }
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new StyleTileAccessibleObject(this);
        }

        private sealed class StyleTileAccessibleObject : ControlAccessibleObject
        {
            private readonly PosterStyleTile _owner;

            public StyleTileAccessibleObject(PosterStyleTile owner) : base(owner)
            {
                _owner = owner;
            }

            public override string DefaultAction { get { return "选择"; } }
            public override void DoDefaultAction() { _owner.PerformClick(); }
            public override AccessibleRole Role { get { return AccessibleRole.RadioButton; } }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates state = base.State;
                    if (_owner.Selected) state |= AccessibleStates.Checked;
                    if (!_owner.Enabled) state |= AccessibleStates.Unavailable;
                    return state;
                }
            }
        }
    }
}
