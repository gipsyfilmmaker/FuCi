using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>海报预览台：暖灰圆角底板 + 带轻微投影的 3:4 海报预览。</summary>
    internal sealed class PosterPreview : Control
    {
        private Bitmap _image;
        private string _accessibleSummary = "尚未生成诗卡预览。";

        public PosterPreview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Canvas;
            AccessibleName = "诗卡预览";
            AccessibleDescription = _accessibleSummary;
            AccessibleRole = AccessibleRole.Graphic;
        }

        public void SetImage(Bitmap image, string accessibleSummary)
        {
            _image = image;
            _accessibleSummary = string.IsNullOrEmpty(accessibleSummary) ? "诗卡预览" : accessibleSummary;
            AccessibleDescription = _accessibleSummary;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Palette.Canvas);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (Width < 20 || Height < 20) return;

            RectangleF panel = new RectangleF(0.8f, 0.8f, Width - 1.6f, Height - 1.6f);
            PaintHelper.FillRounded(graphics, panel, UiScale.SF(16f), Palette.PaperSoft);
            PaintHelper.DrawRounded(graphics, panel, UiScale.SF(16f), Palette.BorderSoft, 1f);

            if (_image == null)
            {
                TextRenderer.DrawText(graphics, "正在准备预览…", UiFonts.Ui(10f, FontStyle.Regular),
                    ClientRectangle, Palette.InkSoft,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            int pad = UiScale.S(22);
            RectangleF area = new RectangleF(pad, pad - UiScale.S(2), Width - pad * 2, Height - pad * 2 + UiScale.S(4));
            if (area.Width <= 10 || area.Height <= 10) return;
            float aspect = _image.Width / (float)_image.Height;
            float imageHeight = area.Height;
            float imageWidth = imageHeight * aspect;
            if (imageWidth > area.Width)
            {
                imageWidth = area.Width;
                imageHeight = imageWidth / aspect;
            }

            RectangleF poster = new RectangleF(
                area.X + (area.Width - imageWidth) / 2f,
                area.Y + (area.Height - imageHeight) / 2f,
                imageWidth, imageHeight);

            float radius = UiScale.SF(6f);
            RectangleF shadow = new RectangleF(poster.X + UiScale.S(5f), poster.Y + UiScale.S(9f), poster.Width, poster.Height);
            PaintHelper.FillRounded(graphics, shadow, radius, Color.FromArgb(30, 31, 45, 42));
            PaintHelper.FillRounded(graphics, new RectangleF(poster.X + UiScale.S(2f), poster.Y + UiScale.S(5f), poster.Width, poster.Height),
                radius, Color.FromArgb(18, 31, 45, 42));

            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            using (GraphicsPath clip = PaintHelper.RoundedRectangle(poster, radius))
            {
                using (Region oldClip = graphics.Clip)
                {
                    graphics.SetClip(clip, CombineMode.Replace);
                    graphics.DrawImage(_image, poster);
                    graphics.Clip = oldClip;
                }
            }

            PaintHelper.DrawRounded(graphics, poster, radius, Color.FromArgb(38, 31, 45, 42), 1f);
        }
    }
}
