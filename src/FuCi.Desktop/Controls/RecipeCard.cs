using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FuCi.Desktop.Controls
{
    /// <summary>左侧“造诗配方”卡：三枚滑杆、快捷配方与主按钮。</summary>
    internal sealed class RecipeCard : CardPanel
    {
        private readonly ParameterSlider _countSlider;
        private readonly ParameterSlider _lineSlider;
        private readonly ParameterSlider _poemSlider;
        private readonly PillButton _generateButton;
        private readonly PillButton _lexiconButton;
        private readonly PillButton[] _presetButtons;
        private readonly string[] _presetNames;
        private readonly int[,] _presets;
        private bool _applyingPreset;

        public event EventHandler GenerateRequested;
        public event EventHandler ParametersChanged;
        public event EventHandler LexiconRequested;

        public RecipeCard()
        {
            _presetNames = new string[] { "微醺", "成瘾", "失控" };
            _presets = new int[,]
            {
                { 6, 8, 56 },
                { 18, 11, 110 },
                { 60, 14, 210 }
            };

            _countSlider = new ParameterSlider();
            _countSlider.Title = "生成数量";
            _countSlider.Unit = "首";
            _countSlider.Minimum = FuCi.Core.GenerationLimits.MinCount;
            _countSlider.Maximum = FuCi.Core.GenerationLimits.MaxCount;
            _countSlider.Value = FuCi.Core.GenerationLimits.DefaultCount;
            _countSlider.AccessibleName = "生成数量（首）";
            _countSlider.Hint = "一次最多 100 首，批量也不费劲";

            _lineSlider = new ParameterSlider();
            _lineSlider.Title = "平均单句长度";
            _lineSlider.Unit = "字";
            _lineSlider.Minimum = FuCi.Core.GenerationLimits.MinAverageLineLength;
            _lineSlider.Maximum = FuCi.Core.GenerationLimits.MaxAverageLineLength;
            _lineSlider.Value = FuCi.Core.GenerationLimits.DefaultAverageLineLength;
            _lineSlider.AccessibleName = "平均单句长度（字）";
            _lineSlider.Hint = "每行平均字数；仅计汉字，不含标点";

            _poemSlider = new ParameterSlider();
            _poemSlider.Title = "平均每首诗的字数";
            _poemSlider.Unit = "字";
            _poemSlider.Minimum = FuCi.Core.GenerationLimits.MinAveragePoemLength;
            _poemSlider.Maximum = FuCi.Core.GenerationLimits.MaxAveragePoemLength;
            _poemSlider.Value = FuCi.Core.GenerationLimits.DefaultAveragePoemLength;
            _poemSlider.AccessibleName = "平均每首诗的字数（字）";
            _poemSlider.Hint = "正文总字数；不含标题、序号与标点";

            _generateButton = new PillButton();
            _generateButton.Text = "开始造诗  →";
            _generateButton.Font = UiFonts.Ui(12f, FontStyle.Bold);
            _generateButton.FillColor = Palette.Accent;
            _generateButton.HoverFillColor = Palette.AccentDark;
            _generateButton.PressedFillColor = Palette.AccentDark;
            _generateButton.TextColor = Palette.Cream;
            _generateButton.BorderColor = Palette.Accent;
            _generateButton.BorderWidth = 0f;
            _generateButton.CornerRadius = 11f;
            _generateButton.DisabledFillColor = PaintHelper.Mix(Palette.Accent, Palette.Paper, 0.5f);
            _generateButton.DisabledTextColor = Palette.Cream;
            _generateButton.DisabledBorderColor = Palette.Accent;
            _generateButton.AccessibleName = "开始造诗";
            _generateButton.AccessibleDescription = "按当前配方生成一批现代诗，快捷键 Ctrl+Enter。";
            _generateButton.Click += delegate
            {
                EventHandler handler = GenerateRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };

            _lexiconButton = new PillButton();
            _lexiconButton.Text = "扩充词库";
            _lexiconButton.Font = UiFonts.Ui(8.5f, FontStyle.Bold);
            _lexiconButton.FillColor = Palette.PaperSoft;
            _lexiconButton.HoverFillColor = Palette.AccentSoft;
            _lexiconButton.PressedFillColor = Palette.AccentSoft;
            _lexiconButton.TextColor = Palette.InkSoft;
            _lexiconButton.BorderColor = Palette.Border;
            _lexiconButton.SelectedFillColor = Palette.AccentSoft;
            _lexiconButton.SelectedTextColor = Palette.AccentDark;
            _lexiconButton.SelectedBorderColor = Palette.Accent;
            _lexiconButton.CornerRadius = 8f;
            _lexiconButton.AccessibleName = "扩充词库";
            _lexiconButton.AccessibleDescription = "上传文档提取名词，或导入名词猎手清单来扩充词库。";
            _lexiconButton.Click += delegate
            {
                EventHandler handler = LexiconRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };

            _presetButtons = new PillButton[_presetNames.Length];
            for (int i = 0; i < _presetButtons.Length; i++)
            {
                int presetIndex = i;
                PillButton button = new PillButton();
                button.Text = _presetNames[i];
                button.Font = UiFonts.Ui(9f, FontStyle.Bold);
                button.FillColor = Palette.PaperSoft;
                button.HoverFillColor = Palette.AccentSoft;
                button.PressedFillColor = Palette.AccentSoft;
                button.TextColor = Palette.InkSoft;
                button.BorderColor = Palette.Border;
                button.SelectedFillColor = Palette.Accent;
                button.SelectedTextColor = Palette.Cream;
                button.SelectedBorderColor = Palette.Accent;
                button.CornerRadius = 8f;
                button.AccessibleName = "快捷配方：" + _presetNames[i];
                button.Click += delegate { ApplyPreset(presetIndex); };
                _presetButtons[i] = button;
            }

            Controls.Add(_countSlider);
            Controls.Add(_lineSlider);
            Controls.Add(_poemSlider);
            Controls.Add(_generateButton);
            Controls.Add(_lexiconButton);
            for (int i = 0; i < _presetButtons.Length; i++) Controls.Add(_presetButtons[i]);

            _countSlider.TabIndex = 0;
            _lineSlider.TabIndex = 1;
            _poemSlider.TabIndex = 2;
            _generateButton.TabIndex = 3;
            _lexiconButton.TabIndex = 4;
            for (int i = 0; i < _presetButtons.Length; i++) _presetButtons[i].TabIndex = 5 + i;

            _countSlider.ValueChanged += SliderValueChanged;
            _lineSlider.ValueChanged += SliderValueChanged;
            _poemSlider.ValueChanged += SliderValueChanged;
        }

        public int Count
        {
            get { return _countSlider.Value; }
            set { _countSlider.Value = value; }
        }

        public int AverageLineLength
        {
            get { return _lineSlider.Value; }
            set { _lineSlider.Value = value; }
        }

        public int AveragePoemLength
        {
            get { return _poemSlider.Value; }
            set { _poemSlider.Value = value; }
        }

        public int PresetCount
        {
            get { return _presetNames.Length; }
        }

        public string PresetName(int index)
        {
            return _presetNames[index];
        }

        public void GetPreset(int index, out int count, out int lineLength, out int poemLength)
        {
            count = _presets[index, 0];
            lineLength = _presets[index, 1];
            poemLength = _presets[index, 2];
        }

        public void SetBusy(bool busy)
        {
            _generateButton.Enabled = !busy;
            _generateButton.Text = busy ? "正在造诗  …" : "开始造诗  →";
            _lexiconButton.Enabled = !busy;
            _countSlider.Enabled = !busy;
            _lineSlider.Enabled = !busy;
            _poemSlider.Enabled = !busy;
            for (int i = 0; i < _presetButtons.Length; i++) _presetButtons[i].Enabled = !busy;
        }

        public void FocusGenerateButton()
        {
            if (_generateButton.CanFocus) _generateButton.Focus();
        }

        public void SetLexiconState(int customCount, int builtinCount)
        {
            _lexiconButton.Text = customCount > 0 ? string.Format("词库 +{0}", customCount) : "扩充词库";
            _lexiconButton.Selected = customCount > 0;
            _lexiconButton.AccessibleName = customCount > 0
                ? string.Format("扩充词库，已有 {0} 个自选词", customCount)
                : "扩充词库";
            _lexiconButton.AccessibleDescription = string.Format(
                "当前内置 {0} 个词，自选 {1} 个词。上传文档提取名词，或导入名词猎手清单来扩充词库。", builtinCount, customCount);
        }

        public void AttachToolTips(ToolTip toolTip)
        {
            if (toolTip == null) return;
            toolTip.SetToolTip(_generateButton, "按当前配方造一批新诗。快捷键 Ctrl + Enter。每次都会重新选词。");
            for (int i = 0; i < _presetButtons.Length; i++)
            {
                int count;
                int lineLength;
                int poemLength;
                GetPreset(i, out count, out lineLength, out poemLength);
                toolTip.SetToolTip(_presetButtons[i], string.Format("{0}：{1} 首 · 平均 {2} 字/行 · {3} 字/首。点击直接套用。",
                    _presetNames[i], count, lineLength, poemLength));
            }

            toolTip.SetToolTip(_countSlider, string.Format("一次生成多少首诗。范围 {0}–{1} 首。",
                FuCi.Core.GenerationLimits.MinCount, FuCi.Core.GenerationLimits.MaxCount));
            toolTip.SetToolTip(_lineSlider, string.Format("每个诗行的平均汉字数。范围 {0}–{1} 字。",
                FuCi.Core.GenerationLimits.MinAverageLineLength, FuCi.Core.GenerationLimits.MaxAverageLineLength));
            toolTip.SetToolTip(_poemSlider, string.Format("每首诗正文的平均汉字数。范围 {0}–{1} 字。",
                FuCi.Core.GenerationLimits.MinAveragePoemLength, FuCi.Core.GenerationLimits.MaxAveragePoemLength));
            toolTip.SetToolTip(_lexiconButton, "扩充词库：上传 TXT、Markdown、Word、PPT、Excel 等文档，在本地挑出名词；也可以导入名词猎手导出的清单。");
        }

        private void ApplyPreset(int index)
        {
            int count;
            int lineLength;
            int poemLength;
            GetPreset(index, out count, out lineLength, out poemLength);
            _applyingPreset = true;
            try
            {
                _countSlider.Value = count;
                _lineSlider.Value = lineLength;
                _poemSlider.Value = poemLength;
            }
            finally
            {
                _applyingPreset = false;
            }

            UpdatePresetSelection();
            OnParametersChanged();
        }

        private void SliderValueChanged(object sender, EventArgs e)
        {
            if (_applyingPreset) return;
            UpdatePresetSelection();
            OnParametersChanged();
        }

        private void OnParametersChanged()
        {
            EventHandler handler = ParametersChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void UpdatePresetSelection()
        {
            for (int i = 0; i < _presetButtons.Length; i++)
            {
                bool selected = _countSlider.Value == _presets[i, 0]
                    && _lineSlider.Value == _presets[i, 1]
                    && _poemSlider.Value == _presets[i, 2];
                _presetButtons[i].Selected = selected;
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            ArrangeChildren();
        }

        private void ArrangeChildren()
        {
            if (Width <= 0 || _countSlider == null) return;
            int left = UiScale.S(22);
            int width = Width - left * 2;
            if (width < 40) return;

            bool compact = Height < UiScale.S(540);
            _countSlider.Compact = compact;
            _lineSlider.Compact = compact;
            _poemSlider.Compact = compact;

            if (compact)
            {
                _countSlider.SetBounds(left, UiScale.S(80), width, UiScale.S(67));
                _lineSlider.SetBounds(left, UiScale.S(148), width, UiScale.S(67));
                _poemSlider.SetBounds(left, UiScale.S(216), width, UiScale.S(67));
                _generateButton.SetBounds(left, UiScale.S(291), width, UiScale.S(44));
            }
            else
            {
                _countSlider.SetBounds(left, UiScale.S(91), width, UiScale.S(83));
                _lineSlider.SetBounds(left, UiScale.S(176), width, UiScale.S(83));
                _poemSlider.SetBounds(left, UiScale.S(261), width, UiScale.S(83));
                _generateButton.SetBounds(left, UiScale.S(359), width, UiScale.S(49));
            }

            int chipGap = UiScale.S(6);
            int captionSpace = UiScale.S(67);
            int chipWidth = (width - captionSpace - chipGap * 2) / 3;
            int chipTop = UiScale.S(compact ? 344 : 425);
            int chipHeight = UiScale.S(compact ? 27 : 29);
            int chipX = left + captionSpace;
            for (int i = 0; i < _presetButtons.Length; i++)
            {
                _presetButtons[i].SetBounds(chipX + i * (chipWidth + chipGap), chipTop, chipWidth, chipHeight);
            }

            int lexiconWidth = UiScale.S(90);
            int lexiconHeight = UiScale.S(compact ? 26 : 27);
            int lexiconTop = UiScale.S(compact ? 395 : 494);
            _lexiconButton.SetBounds(left + width - lexiconWidth, lexiconTop, lexiconWidth, lexiconHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            if (Width <= 0 || Height < UiScale.S(20)) return;

            int left = UiScale.S(22);
            int width = Width - left * 2;
            if (width < 40) return;
            bool compact = Height < UiScale.S(540);
            int kickerTop = compact ? 11 : 16;
            int headlineTop = compact ? 28 : 34;
            int subtitleTop = compact ? 57 : 65;

            // 眉题 + 细线
            string kicker = "造诗配方";
            Font kickerFont = UiFonts.Ui(9.5f, FontStyle.Bold);
            Rectangle kickerBounds = new Rectangle(left, UiScale.S(kickerTop), width, UiScale.S(18));
            TextRenderer.DrawText(graphics, kicker, kickerFont, kickerBounds, Palette.Accent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int kickerWidth = PaintHelper.MeasureTextWidth(graphics, kicker, kickerFont);
            int ruleStart = left + kickerWidth + UiScale.S(11);
            int ruleEnd = left + width - UiScale.S(2);
            if (ruleEnd > ruleStart)
            {
                using (Pen rule = new Pen(Palette.Border, 1f))
                {
                    float ruleY = UiScale.S(kickerTop + 9f) + 0.5f;
                    graphics.DrawLine(rule, ruleStart, ruleY, ruleEnd, ruleY);
                }
            }

            // 主标题与副标题
            TextRenderer.DrawText(graphics, "三枚旋钮，批量造诗", UiFonts.Title(17.5f, FontStyle.Bold),
                new Rectangle(left, UiScale.S(headlineTop), width, UiScale.S(compact ? 30 : 31)), Palette.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(graphics, "词藻管够，逻辑不包。", UiFonts.Ui(9f, FontStyle.Regular),
                new Rectangle(left, UiScale.S(subtitleTop), width, UiScale.S(19)), Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            // 快捷配方的小标题
            int chipTop = UiScale.S(compact ? 344 : 425);
            int chipHeight = UiScale.S(compact ? 27 : 29);
            TextRenderer.DrawText(graphics, "快捷配方", UiFonts.Ui(8.5f, FontStyle.Bold),
                new Rectangle(left, chipTop, UiScale.S(62), chipHeight), Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // 脚注一：计数口径
            int separatorY = UiScale.S(compact ? 380 : 474);
            using (Pen separator = new Pen(Palette.BorderSoft, 1f))
            {
                graphics.DrawLine(separator, left, separatorY, left + width, separatorY);
            }

            int footOneTop = compact ? 387 : 482;
            TextRenderer.DrawText(graphics, "计数只算汉字，不含标题与标点。", UiFonts.Ui(8.5f, FontStyle.Regular),
                new Rectangle(left, UiScale.S(footOneTop), width, UiScale.S(18)), Palette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            int footTextTop = compact ? 399 : 500;
            int footTextWidth = Math.Max(UiScale.S(20), width - _lexiconButton.Width - UiScale.S(8));
            TextRenderer.DrawText(graphics, "Ctrl + Enter 开写 · 纯离线", UiFonts.Ui(8.5f, FontStyle.Regular),
                new Rectangle(left, UiScale.S(footTextTop), footTextWidth, UiScale.S(21)), Palette.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }
}
