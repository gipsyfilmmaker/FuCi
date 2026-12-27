using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>右侧诗稿页眉：标题、当前首数小签、复制全部与保存 TXT。</summary>
    internal sealed class OutputHeader : Control
    {
        private readonly PillButton _copyButton;
        private readonly PillButton _exportButton;
        private readonly PillButton _imageButton;
        private string _countText = "等待落笔";
        private bool _hasContent;

        public event EventHandler CopyRequested;
        public event EventHandler ExportRequested;
        public event EventHandler ImageRequested;

        public OutputHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Paper;

            _copyButton = CreateSecondaryButton("复制全部", "复制全部诗稿到剪贴板，快捷键 Ctrl+Shift+C。");
            _exportButton = CreateSecondaryButton("保存 TXT", "把全部诗稿保存为 UTF-8 文本文件，快捷键 Ctrl+S。");
            _imageButton = new PillButton();
            _imageButton.Text = "做成图片";
            _imageButton.Font = UiFonts.Ui(9f, FontStyle.Bold);
            _imageButton.FillColor = Palette.Accent;
            _imageButton.HoverFillColor = Palette.AccentDark;
            _imageButton.PressedFillColor = Palette.AccentDark;
            _imageButton.TextColor = Palette.Cream;
            _imageButton.BorderColor = Palette.Accent;
            _imageButton.BorderWidth = 0f;
            _imageButton.DisabledFillColor = PaintHelper.Mix(Palette.Accent, Palette.Paper, 0.5f);
            _imageButton.DisabledTextColor = Palette.Cream;
            _imageButton.DisabledBorderColor = Palette.Accent;
            _imageButton.CornerRadius = 8.5f;
            _imageButton.AccessibleName = "做成图片";
            _imageButton.AccessibleDescription = "把当前这一批里的任一首诗做成一张或多张 3:4 海报图片，可选择多款样式，快捷键 Ctrl+Shift+P。";
            _imageButton.Enabled = false;
            _copyButton.Enabled = false;
            _exportButton.Enabled = false;
            _copyButton.Click += delegate
            {
                EventHandler handler = CopyRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };
            _exportButton.Click += delegate
            {
                EventHandler handler = ExportRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };
            _imageButton.Click += delegate
            {
                EventHandler handler = ImageRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };

            Controls.Add(_copyButton);
            Controls.Add(_exportButton);
            Controls.Add(_imageButton);
            _copyButton.TabIndex = 0;
            _exportButton.TabIndex = 1;
            _imageButton.TabIndex = 2;
        }

        private static PillButton CreateSecondaryButton(string text, string description)
        {
            PillButton button = new PillButton();
            button.Text = text;
            button.Font = UiFonts.Ui(9f, FontStyle.Bold);
            button.FillColor = Palette.Paper;
            button.HoverFillColor = Palette.PaperSoft;
            button.PressedFillColor = Palette.Track;
            button.TextColor = Palette.Ink;
            button.BorderColor = Palette.Border;
            button.DisabledFillColor = Palette.Paper;
            button.DisabledTextColor = Palette.DisabledText;
            button.DisabledBorderColor = Palette.BorderSoft;
            button.CornerRadius = 8.5f;
            button.BorderWidth = 1f;
            button.AccessibleName = text;
            button.AccessibleDescription = description;
            return button;
        }

        public void SetContentState(int count, bool hasContent)
        {
            _hasContent = hasContent;
            _countText = hasContent
                ? string.Format(CultureInfo.InvariantCulture, "已得 {0} 首", count)
                : "等待落笔";
            _copyButton.Enabled = hasContent;
            _exportButton.Enabled = hasContent;
            _imageButton.Enabled = hasContent;
            Invalidate();
        }

        public void SetBusy(bool busy)
        {
            _copyButton.Enabled = !busy && _hasContent;
            _exportButton.Enabled = !busy && _hasContent;
            _imageButton.Enabled = !busy && _hasContent;
        }

        public void AttachToolTips(ToolTip toolTip)
        {
            if (toolTip == null) return;
            toolTip.SetToolTip(_copyButton, "把当前全部诗稿（含标题、序号、腔调标签）复制到剪贴板。快捷键 Ctrl+Shift+C。");
            toolTip.SetToolTip(_exportButton, "把当前全部诗稿保存为 UTF-8 文本文件，可直接用记事本打开。快捷键 Ctrl+S。");
            toolTip.SetToolTip(_imageButton, "把诗做成 3:4 的分享海报：4 款样式、实时预览、1080×1440 PNG；长诗自动排成一组诗卡。");
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            ArrangeButtons();
        }

        private void ArrangeButtons()
        {
            if (Width <= 0 || _copyButton == null) return;
            int buttonHeight = UiScale.S(32);
            int gap = UiScale.S(8);
            int top = (Height - buttonHeight) / 2;
            int imageWidth = UiScale.S(104);
            int exportWidth = UiScale.S(92);
            int copyWidth = UiScale.S(88);
            _imageButton.SetBounds(Width - imageWidth, top, imageWidth, buttonHeight);
            _exportButton.SetBounds(Width - imageWidth - gap - exportWidth, top, exportWidth, buttonHeight);
            _copyButton.SetBounds(Width - imageWidth - gap - exportWidth - gap - copyWidth, top, copyWidth, buttonHeight);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < UiScale.S(20) || Height < UiScale.S(10)) return;
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            graphics.Clear(BackColor);

            Font titleFont = UiFonts.Title(18f, FontStyle.Bold);
            Rectangle titleBounds = new Rectangle(0, UiScale.S(4), UiScale.S(78), UiScale.S(35));
            TextRenderer.DrawText(graphics, "诗稿", titleFont, titleBounds, Palette.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int titleWidth = PaintHelper.MeasureTextWidth(graphics, "诗稿", titleFont);

            Font pillFont = UiFonts.Ui(8.5f, FontStyle.Bold);
            int textWidth = PaintHelper.MeasureTextWidth(graphics, _countText, pillFont);
            int pillHeight = UiScale.S(24);
            int padX = UiScale.S(10);
            int pillX = titleWidth + UiScale.S(10);
            int pillY = (Height - pillHeight) / 2;
            int pillWidth = textWidth + padX * 2;
            RectangleF pillBounds = new RectangleF(pillX, pillY, pillWidth, pillHeight - 1);
            Color pillFill = _hasContent ? Palette.AccentSoft : Palette.PaperSoft;
            Color pillBorder = _hasContent ? Color.FromArgb(241, 213, 198) : Palette.Border;
            Color pillText = _hasContent ? Palette.AccentDark : Palette.InkSoft;
            PaintHelper.FillRounded(graphics, pillBounds, UiScale.SF(pillHeight / 2f), pillFill);
            PaintHelper.DrawRounded(graphics, pillBounds, UiScale.SF(pillHeight / 2f), pillBorder, 1f);
            TextRenderer.DrawText(graphics, _countText, pillFont,
                new Rectangle(pillX, pillY - UiScale.S(1), pillWidth, pillHeight), pillText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            using (Pen divider = new Pen(Palette.BorderSoft, 1f))
            {
                graphics.DrawLine(divider, 0, Height - 1, Width, Height - 1);
            }
        }
    }
}
