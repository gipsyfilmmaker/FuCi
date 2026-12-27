using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>尚未造诗时的空稿页：一圈“词藻轨道”、三枚漂浮的词签和一封短提示。</summary>
    internal sealed class EmptyState : Control
    {
        public EmptyState()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Paper;
            AccessibleName = "空稿提示";
            AccessibleDescription = "这一页还空着。调好左侧配方后，点击开始造诗。";
            AccessibleRole = AccessibleRole.StaticText;
            TabStop = false;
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
            // 布局初期控件可能只有默认的 100×100；等版面稳定后再画插画与文案。
            if (Width < UiScale.S(230) || Height < UiScale.S(240)) return;
            int cx = Width / 2;
            int cy = Height / 2;
            int orbitCenterY = cy - UiScale.S(43);
            float orbitRadius = UiScale.SF(55f);

            // 轨道
            using (Pen orbit = new Pen(Palette.Border, UiScale.SF(1.1f)))
            {
                graphics.DrawEllipse(orbit, cx - orbitRadius, orbitCenterY - orbitRadius,
                    orbitRadius * 2f, orbitRadius * 2f);
            }

            // 轨道上的两颗小星
            using (SolidBrush accentDot = new SolidBrush(Palette.Accent))
            using (SolidBrush mossDot = new SolidBrush(Palette.Moss))
            {
                float r = UiScale.SF(3.6f);
                float ax = cx + orbitRadius * 0.70f;
                float ay = orbitCenterY - orbitRadius * 0.70f;
                graphics.FillEllipse(accentDot, ax - r, ay - r, r * 2f, r * 2f);
                float bx = cx - orbitRadius * 0.74f;
                float by = orbitCenterY + orbitRadius * 0.67f;
                float r2 = UiScale.SF(3.1f);
                graphics.FillEllipse(mossDot, bx - r2, by - r2, r2 * 2f, r2 * 2f);
            }

            // 中央朱砂圈：待落笔
            float sealRadius = UiScale.SF(31f);
            using (SolidBrush sealFill = new SolidBrush(Palette.Paper))
            using (Pen sealBorder = new Pen(Palette.Accent, UiScale.SF(1.6f)))
            {
                graphics.FillEllipse(sealFill, cx - sealRadius, orbitCenterY - sealRadius, sealRadius * 2f, sealRadius * 2f);
                graphics.DrawEllipse(sealBorder, cx - sealRadius, orbitCenterY - sealRadius, sealRadius * 2f, sealRadius * 2f);
            }
            TextRenderer.DrawText(graphics, "待落笔", UiFonts.Title(12f, FontStyle.Bold),
                new Rectangle((int)(cx - sealRadius), (int)(orbitCenterY - sealRadius), (int)(sealRadius * 2f), (int)(sealRadius * 2f)),
                Palette.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // 三枚漂浮词签
            DrawWordChip(graphics, "月亮", cx - UiScale.S(72), orbitCenterY - UiScale.S(29));
            DrawWordChip(graphics, "修辞", cx + UiScale.S(68), orbitCenterY - UiScale.S(26));
            DrawWordChip(graphics, "邮差", cx - UiScale.S(1), orbitCenterY + UiScale.S(50));

            // 空稿文案
            int headlineY = cy + UiScale.S(30);
            TextRenderer.DrawText(graphics, "这一页还空着", UiFonts.Title(17.5f, FontStyle.Bold),
                new Rectangle(UiScale.S(16), headlineY, Width - UiScale.S(32), UiScale.S(32)), Palette.Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(graphics, "拧好左边的配方，点一下「开始造诗」。", UiFonts.Ui(9.5f, FontStyle.Regular),
                new Rectangle(UiScale.S(16), headlineY + UiScale.S(35), Width - UiScale.S(32), UiScale.S(23)), Palette.InkSoft,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(graphics, "不用联网，词藻都在本机。", UiFonts.Ui(8.5f, FontStyle.Regular),
                new Rectangle(UiScale.S(16), headlineY + UiScale.S(61), Width - UiScale.S(32), UiScale.S(21)), Palette.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private static void DrawWordChip(Graphics graphics, string text, int centerX, int centerY)
        {
            Font font = UiFonts.Ui(8.5f, FontStyle.Bold);
            Size textSize = TextRenderer.MeasureText(graphics, text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int padX = UiScale.S(9);
            int width = textSize.Width + padX * 2;
            int height = UiScale.S(24);
            RectangleF bounds = new RectangleF(centerX - width / 2f, centerY - height / 2f, width, height);
            PaintHelper.FillRounded(graphics, bounds, UiScale.SF(12f), Palette.PaperSoft);
            PaintHelper.DrawRounded(graphics, bounds, UiScale.SF(12f), Palette.Border, 1f);
            TextRenderer.DrawText(graphics, text, font,
                new Rectangle((int)bounds.X, (int)bounds.Y - UiScale.S(1), width, height), Palette.InkSoft,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
