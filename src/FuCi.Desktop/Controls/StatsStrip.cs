using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using FuCi.Core;

namespace FuCi.Desktop.Controls
{
    /// <summary>诗稿页脚：显示实测平均值、总字数、用时，以及“已复制 / 已保存”的短暂回执。</summary>
    internal sealed class StatsStrip : Control
    {
        private readonly Timer _noticeTimer;
        private string _leftText = string.Empty;
        private string _rightText = string.Empty;
        private string _speedText = string.Empty;
        private string _noticeText = string.Empty;
        private string _accessibilityText = string.Empty;

        public StatsStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Paper;
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = "诗稿统计与状态";

            _noticeTimer = new Timer();
            _noticeTimer.Interval = 4500;
            _noticeTimer.Tick += delegate
            {
                _noticeTimer.Stop();
                _noticeText = string.Empty;
                UpdateAccessibility();
                Invalidate();
            };
        }

        public void ShowIdle(int count, int averageLineLength, int averagePoemLength)
        {
            _noticeTimer.Stop();
            _noticeText = string.Empty;
            _leftText = string.Format(CultureInfo.InvariantCulture,
                "配方：{0} 首 · 平均 {1} 字/行 · {2} 字/首", count, averageLineLength, averagePoemLength);
            _rightText = "本地引擎就绪";
            _speedText = _rightText;
            UpdateAccessibility();
            Invalidate();
        }

        public void ShowBatch(PoemBatch batch, TimeSpan elapsed)
        {
            _noticeTimer.Stop();
            _noticeText = string.Empty;
            _leftText = string.Format(CultureInfo.InvariantCulture,
                "实测 {0:0.0} 字/行 · {1:0.0} 字/首 · 共 {2:N0} 字",
                batch.AverageLineLength, batch.AveragePoemLength, batch.TotalCharacters);
            string seconds;
            if (elapsed.TotalSeconds < 0.005d) seconds = "<0.01 秒";
            else seconds = elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " 秒";
            _speedText = string.Format(CultureInfo.InvariantCulture, "{0} 首 · 用时 {1}", batch.Poems.Count, seconds);
            _rightText = _speedText;
            UpdateAccessibility();
            Invalidate();
        }

        public void ShowNotice(string notice)
        {
            _noticeText = notice ?? string.Empty;
            _rightText = _noticeText;
            _noticeTimer.Stop();
            if (_noticeText.Length > 0) _noticeTimer.Start();
            UpdateAccessibility();
            Invalidate();
        }

        private void UpdateAccessibility()
        {
            string combined = _leftText + "。" + _rightText;
            _accessibilityText = combined;
            AccessibleDescription = combined;
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new StatsAccessibleObject(this);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            graphics.Clear(BackColor);
            if (Width < 20 || Height < 4) return;
            using (Pen line = new Pen(Palette.BorderSoft, 1f))
            {
                graphics.DrawLine(line, 0, 0, Width, 0);
            }

            int top = UiScale.S(1);
            int height = Height - top;
            Font textFont = UiFonts.Ui(9f, FontStyle.Regular);
            Font noticeFont = UiFonts.Ui(9f, FontStyle.Bold);

            bool showingNotice = _noticeText.Length > 0;
            string right = showingNotice ? _noticeText : _speedText;
            Color rightColor = showingNotice ? Palette.AccentDark : Palette.InkSoft;
            Font rightFont = showingNotice ? noticeFont : textFont;
            int rightWidth = Math.Min(Width / 2, PaintHelper.MeasureTextWidth(graphics, right, rightFont) + UiScale.S(4));
            int rightX = Width - rightWidth;
            Rectangle leftBounds = new Rectangle(0, top, Math.Max(0, rightX - UiScale.S(14)), height);
            TextRenderer.DrawText(graphics, _leftText, textFont, leftBounds, Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            Rectangle rightBounds = new Rectangle(rightX, top, rightWidth, height);
            TextRenderer.DrawText(graphics, right, rightFont, rightBounds, rightColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _noticeTimer.Stop();
                _noticeTimer.Dispose();
            }

            base.Dispose(disposing);
        }

        private sealed class StatsAccessibleObject : ControlAccessibleObject
        {
            private readonly StatsStrip _owner;

            public StatsAccessibleObject(StatsStrip owner) : base(owner)
            {
                _owner = owner;
            }

            public override string Value
            {
                get { return _owner._accessibilityText; }
            }
        }
    }
}
