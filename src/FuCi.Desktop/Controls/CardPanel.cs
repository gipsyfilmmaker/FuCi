using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>圆角纸面卡片。子控件放在 Padding 以内，四角露出父级画布。</summary>
    internal class CardPanel : Panel
    {
        private int _cornerRadius = 14;
        private Color _fillColor = Palette.Paper;
        private Color _borderColor = Palette.Border;

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Canvas;
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Palette.Canvas);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            PaintHelper.FillRounded(e.Graphics, rect, UiScale.SF(_cornerRadius), _fillColor);
            PaintHelper.DrawRounded(e.Graphics, rect, UiScale.SF(_cornerRadius), _borderColor, 1f);
        }
    }
}
