using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>页眉：朱砂小印似的“浮”字徽标、品牌名，以及右侧的离线状态签。</summary>
    internal sealed class Masthead : Control
    {
        private const string StatusText = "纯离线 · 零模型 · 不联网";
        private readonly PillButton _settingsButton;

        public event EventHandler SettingsRequested;

        public PillButton SettingsButton
        {
            get { return _settingsButton; }
        }

        public Masthead()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Canvas;
            AccessibleName = "浮辞 · 批量现代诗生成器";
            AccessibleDescription = "本地离线的批量现代诗生成器，不调用 AI 模型，不联网。";
            AccessibleRole = AccessibleRole.StaticText;
            TabStop = false;

            _settingsButton = new PillButton();
            _settingsButton.Text = "设置";
            _settingsButton.BackColor = Palette.Canvas;
            _settingsButton.Font = UiFonts.Ui(9f, FontStyle.Bold);
            _settingsButton.FillColor = Palette.Paper;
            _settingsButton.HoverFillColor = Palette.AccentSoft;
            _settingsButton.PressedFillColor = Palette.Track;
            _settingsButton.TextColor = Palette.InkSoft;
            _settingsButton.BorderColor = Palette.Border;
            _settingsButton.CornerRadius = 16f;
            _settingsButton.BorderWidth = 1f;
            _settingsButton.AccessibleName = "设置";
            _settingsButton.AccessibleDescription = "打开设置：调整默认输出文件夹。";
            _settingsButton.Click += delegate
            {
                EventHandler handler = SettingsRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };
            Controls.Add(_settingsButton);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            ArrangeChildren();
        }

        private void ArrangeChildren()
        {
            if (_settingsButton == null) return;
            int buttonWidth = UiScale.S(76);
            int buttonHeight = UiScale.S(32);
            _settingsButton.SetBounds(Width - buttonWidth, (Height - buttonHeight) / 2, buttonWidth, buttonHeight);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < UiScale.S(40) || Height < UiScale.S(20)) return;
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int logoSide = UiScale.S(42);
            int logoX = 0;
            int logoY = UiScale.S(4);
            RectangleF logoBounds = new RectangleF(logoX, logoY, logoSide, logoSide);
            PaintHelper.FillRounded(graphics, logoBounds, UiScale.SF(11f), Palette.Moss);

            // 徽标里的“浮”：奶白色书法字 + 右上角一点朱砂。
            Font glyphFont = UiFonts.Title(21f, FontStyle.Bold);
            Rectangle glyphBounds = new Rectangle(logoX, logoY + UiScale.S(1), logoSide, logoSide - UiScale.S(1));
            TextRenderer.DrawText(graphics, "浮", glyphFont, glyphBounds, Palette.Cream,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            float dotRadius = UiScale.SF(3.1f);
            float dotX = logoX + logoSide - UiScale.SF(9f);
            float dotY = logoY + UiScale.SF(9f);
            using (SolidBrush dotBrush = new SolidBrush(Palette.Accent))
            {
                graphics.FillEllipse(dotBrush, dotX - dotRadius, dotY - dotRadius, dotRadius * 2f, dotRadius * 2f);
            }

            // 品牌名与副标题。
            int brandX = logoX + logoSide + UiScale.S(13);
            TextRenderer.DrawText(graphics, "浮辞", UiFonts.Title(24f, FontStyle.Bold),
                new Rectangle(brandX, UiScale.S(-3), UiScale.S(120), UiScale.S(35)), Palette.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(graphics, "批量现代诗生成器  /  FUSHI VERSE WORKS", UiFonts.Ui(8.5f, FontStyle.Regular),
                new Rectangle(brandX + UiScale.S(2), UiScale.S(32), UiScale.S(320), UiScale.S(18)), Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            // 右侧离线状态签。
            Font statusFont = UiFonts.Ui(9.5f, FontStyle.Regular);
            int textWidth = PaintHelper.MeasureTextWidth(graphics, StatusText, statusFont);
            int badgeHeight = UiScale.S(32);
            int padLeft = UiScale.S(14);
            int padRight = UiScale.S(15);
            int dotSize = UiScale.S(7);
            int dotGap = UiScale.S(8);
            int badgeWidth = padLeft + dotSize + dotGap + textWidth + padRight;
            int settingsWidth = UiScale.S(76);
            int settingsGap = UiScale.S(8);
            int badgeX = Width - settingsWidth - settingsGap - badgeWidth;
            int badgeY = (Height - badgeHeight) / 2;
            RectangleF badgeBounds = new RectangleF(badgeX, badgeY, badgeWidth - 1, badgeHeight - 1);
            PaintHelper.FillRounded(graphics, badgeBounds, UiScale.SF(badgeHeight / 2f), Palette.Paper);
            PaintHelper.DrawRounded(graphics, badgeBounds, UiScale.SF(badgeHeight / 2f), Palette.Border, 1f);

            int dotLeft = badgeX + padLeft;
            int dotTop = badgeY + (badgeHeight - dotSize) / 2;
            using (SolidBrush statusDot = new SolidBrush(Palette.Moss))
            {
                graphics.FillEllipse(statusDot, dotLeft, dotTop, dotSize, dotSize);
            }

            TextRenderer.DrawText(graphics, StatusText, statusFont,
                new Rectangle(dotLeft + dotSize + dotGap, badgeY, textWidth + UiScale.S(2), badgeHeight), Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
