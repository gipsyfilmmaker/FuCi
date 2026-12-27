using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using FuCi.Core;
using FuCi.Desktop.Controls;
using FuCi.Desktop.Posters;

namespace FuCi.Desktop
{
    /// <summary>
    /// “诗卡工坊”对话框：选诗 → 选样式 → 翻页预览 → 保存 PNG。
    /// 所有渲染都在本机 GDI+ 内存位图中完成，不上传、不改动原诗稿。
    /// </summary>
    internal sealed class ImageExportDialog : Form
    {
        private readonly PoemBatch _batch;
        private readonly IPosterTheme[] _themes;
        private PosterDocument[] _documents;
        private Bitmap[] _thumbnailBitmaps;
        private Bitmap _previewBitmap;
        private int _poemIndex;
        private int _themeIndex;
        private int _pageIndex;
        private bool _suppressComboEvents;
        private bool _busy;

        private PosterPreview _preview;
        private CardPanel _sideCard;
        private ComboBox _poemCombo;
        private PillButton _previousPoemButton;
        private PillButton _nextPoemButton;
        private Label _selectLabel;
        private Label _styleLabel;
        private PosterStyleTile[] _styleTiles;
        private PillButton _previousPageButton;
        private PillButton _nextPageButton;
        private Label _pageLabel;
        private Label _taglineLabel;
        private Label _statusLabel;
        private PillButton _saveButton;
        private ToolTip _toolTip;
        private string _resultNotice = string.Empty;
        private readonly string _defaultOutputDirectory;

        public ImageExportDialog(PoemBatch batch, string defaultOutputDirectory)
        {
            if (batch == null) throw new ArgumentNullException("batch");
            _batch = batch;
            _defaultOutputDirectory = defaultOutputDirectory ?? string.Empty;
            _themes = PosterRenderer.CreateThemes();
            _documents = new PosterDocument[_themes.Length];
            _thumbnailBitmaps = new Bitmap[_themes.Length];

            ConfigureWindow();
            BuildControls();
            SizeForScreen();
            InitializeContent();
        }

        public string ResultNotice
        {
            get { return _resultNotice; }
        }

        private static int S(float value) { return UiScale.S(value); }
        private static float SF(float value) { return UiScale.SF(value); }

        private void ConfigureWindow()
        {
            Text = "做成图片 · 浮辞";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Palette.Canvas;
            ForeColor = Palette.Ink;
            Font = UiFonts.Ui(9f, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            DoubleBuffered = true;
            ClientSize = new Size(S(1000), S(690));
        }

        private void SizeForScreen()
        {
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int chromeWidth = Width - ClientSize.Width;
            int chromeHeight = Height - ClientSize.Height;
            int targetWidth = Math.Min(S(1000), workArea.Width - S(18));
            int targetHeight = Math.Min(S(690), workArea.Height - chromeHeight - S(8));
            if (targetHeight < S(480)) targetHeight = Math.Max(S(440), workArea.Height - chromeHeight - S(4));
            ClientSize = new Size(Math.Max(S(760), targetWidth), Math.Max(S(440), targetHeight));
            MinimumSize = new Size(Width, Height);
        }

        private static PillButton MakeSmallButton(string text, string accessibleName, bool accent)
        {
            PillButton button = new PillButton();
            button.Text = text;
            button.Font = UiFonts.Ui(11f, FontStyle.Bold);
            button.FillColor = accent ? Palette.Accent : Palette.PaperSoft;
            button.HoverFillColor = accent ? Palette.AccentDark : Palette.AccentSoft;
            button.PressedFillColor = accent ? Palette.AccentDark : Palette.Track;
            button.TextColor = accent ? Palette.Cream : Palette.Ink;
            button.BorderColor = accent ? Palette.Accent : Palette.Border;
            button.DisabledFillColor = accent ? PaintHelper.Mix(Palette.Accent, Palette.Paper, 0.58f) : Palette.PaperSoft;
            button.DisabledTextColor = accent ? Palette.Cream : Palette.DisabledText;
            button.DisabledBorderColor = Palette.BorderSoft;
            button.CornerRadius = 8f;
            button.AccessibleName = accessibleName;
            return button;
        }

        private static Label MakeLabel(string text, float fontSize, FontStyle style, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.BackColor = Palette.Paper;
            label.ForeColor = color;
            label.Font = UiFonts.Ui(fontSize, style);
            label.Margin = Padding.Empty;
            label.Padding = Padding.Empty;
            return label;
        }

        private void BuildControls()
        {
            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 350;
            _toolTip.ReshowDelay = 100;
            _toolTip.AutoPopDelay = 8000;
            _toolTip.ShowAlways = true;

            _preview = new PosterPreview();
            _preview.Margin = Padding.Empty;

            _sideCard = new CardPanel();
            _sideCard.FillColor = Palette.Paper;
            _sideCard.BorderColor = Palette.Border;
            _sideCard.Margin = Padding.Empty;

            _selectLabel = MakeLabel("选一首", 8.5f, FontStyle.Bold, Palette.InkSoft);
            _styleLabel = MakeLabel("挑一款样式", 8.5f, FontStyle.Bold, Palette.InkSoft);

            _previousPoemButton = MakeSmallButton("‹", "上一首", false);
            _previousPoemButton.Font = UiFonts.Number(15f, FontStyle.Bold);
            _previousPoemButton.CornerRadius = 8f;
            _previousPoemButton.Click += delegate { MovePoem(-1); };

            _nextPoemButton = MakeSmallButton("›", "下一首", false);
            _nextPoemButton.Font = UiFonts.Number(15f, FontStyle.Bold);
            _nextPoemButton.CornerRadius = 8f;
            _nextPoemButton.Click += delegate { MovePoem(1); };

            _poemCombo = new ComboBox();
            _poemCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _poemCombo.FlatStyle = FlatStyle.Flat;
            _poemCombo.BackColor = Palette.Paper;
            _poemCombo.ForeColor = Palette.Ink;
            _poemCombo.Font = UiFonts.Ui(9.2f, FontStyle.Regular);
            _poemCombo.IntegralHeight = false;
            _poemCombo.MaxDropDownItems = 14;
            _poemCombo.AccessibleName = "选择要制成图片的诗";
            for (int i = 0; i < _batch.Poems.Count; i++)
            {
                _poemCombo.Items.Add(string.Format(CultureInfo.InvariantCulture, "{0:00} · {1}", i + 1, _batch.Poems[i].Title));
            }

            _poemCombo.SelectedIndexChanged += delegate
            {
                if (_suppressComboEvents || _busy) return;
                int next = _poemCombo.SelectedIndex;
                if (next < 0 || next == _poemIndex) return;
                _poemIndex = next;
                OnPoemChanged();
            };

            _styleTiles = new PosterStyleTile[_themes.Length];
            for (int i = 0; i < _themes.Length; i++)
            {
                int themeIndex = i;
                PosterStyleTile tile = new PosterStyleTile();
                tile.ThemeName = _themes[i].Name;
                tile.Click += delegate { SelectTheme(themeIndex); };
                _styleTiles[i] = tile;
                _toolTip.SetToolTip(tile, _themes[i].Name + " · " + _themes[i].Tagline);
            }

            _previousPageButton = MakeSmallButton("‹", "上一张诗卡", false);
            _previousPageButton.Font = UiFonts.Number(13f, FontStyle.Bold);
            _previousPageButton.Click += delegate { MovePage(-1); };
            _nextPageButton = MakeSmallButton("›", "下一张诗卡", false);
            _nextPageButton.Font = UiFonts.Number(13f, FontStyle.Bold);
            _nextPageButton.Click += delegate { MovePage(1); };
            _pageLabel = MakeLabel(string.Empty, 8.8f, FontStyle.Bold, Palette.InkSoft);
            _pageLabel.TextAlign = ContentAlignment.MiddleCenter;
            _taglineLabel = MakeLabel(string.Empty, 8.5f, FontStyle.Regular, Palette.InkSoft);
            _taglineLabel.TextAlign = ContentAlignment.MiddleCenter;
            _taglineLabel.AutoEllipsis = true;
            _statusLabel = MakeLabel("长诗会自动拆成一套诗卡。", 8.5f, FontStyle.Regular, Palette.Moss);
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.AutoEllipsis = true;

            _saveButton = new PillButton();
            _saveButton.Font = UiFonts.Ui(11f, FontStyle.Bold);
            _saveButton.FillColor = Palette.Accent;
            _saveButton.HoverFillColor = Palette.AccentDark;
            _saveButton.PressedFillColor = Palette.AccentDark;
            _saveButton.TextColor = Palette.Cream;
            _saveButton.BorderColor = Palette.Accent;
            _saveButton.BorderWidth = 0f;
            _saveButton.CornerRadius = 11f;
            _saveButton.DisabledFillColor = PaintHelper.Mix(Palette.Accent, Palette.Paper, 0.55f);
            _saveButton.DisabledTextColor = Palette.Cream;
            _saveButton.DisabledBorderColor = Palette.Accent;
            _saveButton.Click += delegate { SaveCurrentDocument(); };
            _toolTip.SetToolTip(_saveButton, "保存当前样式、当前这首诗的整套诗卡为 PNG 图片。长诗会自动编号为 _01、_02…");

            _toolTip.SetToolTip(_previousPoemButton, "上一首");
            _toolTip.SetToolTip(_nextPoemButton, "下一首");
            _toolTip.SetToolTip(_previousPageButton, "上一张诗卡");
            _toolTip.SetToolTip(_nextPageButton, "下一张诗卡");
            _toolTip.SetToolTip(_poemCombo, "从这一批里挑一首要制成图片的诗。");

            _sideCard.Controls.Add(_selectLabel);
            _sideCard.Controls.Add(_previousPoemButton);
            _sideCard.Controls.Add(_poemCombo);
            _sideCard.Controls.Add(_nextPoemButton);
            _sideCard.Controls.Add(_styleLabel);
            for (int i = 0; i < _styleTiles.Length; i++) _sideCard.Controls.Add(_styleTiles[i]);
            _sideCard.Controls.Add(_previousPageButton);
            _sideCard.Controls.Add(_pageLabel);
            _sideCard.Controls.Add(_nextPageButton);
            _sideCard.Controls.Add(_taglineLabel);
            _sideCard.Controls.Add(_statusLabel);
            _sideCard.Controls.Add(_saveButton);

            Controls.Add(_preview);
            Controls.Add(_sideCard);
            _previousPoemButton.TabIndex = 1;
            _poemCombo.TabIndex = 2;
            _nextPoemButton.TabIndex = 3;
            for (int i = 0; i < _styleTiles.Length; i++) _styleTiles[i].TabIndex = 4 + i;
            _previousPageButton.TabIndex = 8;
            _nextPageButton.TabIndex = 9;
            _saveButton.TabIndex = 10;
            FormClosed += delegate { _toolTip.Dispose(); };
        }

        private void InitializeContent()
        {
            _suppressComboEvents = true;
            _poemIndex = 0;
            _poemCombo.SelectedIndex = 0;
            _suppressComboEvents = false;
            _themeIndex = 0;
            _pageIndex = 0;
            RebuildDocuments();
            RefreshAllUi();
        }

        private void MovePoem(int delta)
        {
            if (_busy) return;
            int next = _poemIndex + delta;
            if (next < 0 || next >= _batch.Poems.Count) return;
            _suppressComboEvents = true;
            _poemIndex = next;
            _poemCombo.SelectedIndex = next;
            _suppressComboEvents = false;
            OnPoemChanged();
        }

        private void OnPoemChanged()
        {
            _pageIndex = 0;
            _resultNotice = string.Empty;
            RebuildDocuments();
            RefreshAllUi();
            _statusLabel.ForeColor = Palette.Moss;
            _statusLabel.Text = "长诗会自动拆成一套诗卡。";
        }

        private void RebuildDocuments()
        {
            Poem poem = _batch.Poems[_poemIndex];
            for (int i = 0; i < _themes.Length; i++)
            {
                _documents[i] = PosterRenderer.Build(poem, _themes[i]);
                Bitmap oldThumbnail = _thumbnailBitmaps[i];
                Bitmap newThumbnail = PosterRenderer.RenderThumbnail(_documents[i], 0, 300, 400);
                _thumbnailBitmaps[i] = newThumbnail;
                _styleTiles[i].SetThumbnail(newThumbnail, _themes[i].Name + "：" + _themes[i].Tagline);
                if (oldThumbnail != null) oldThumbnail.Dispose();
            }
        }

        private void SelectTheme(int index)
        {
            if (_busy || index < 0 || index >= _themes.Length) return;
            if (_themeIndex == index) return;
            _themeIndex = index;
            _pageIndex = 0;
            _statusLabel.ForeColor = Palette.Moss;
            _statusLabel.Text = "长诗会自动拆成一套诗卡。";
            RefreshAllUi();
        }

        private void MovePage(int delta)
        {
            if (_busy) return;
            PosterDocument doc = _documents[_themeIndex];
            int next = _pageIndex + delta;
            if (next < 0 || next >= doc.PageCount) return;
            _pageIndex = next;
            RefreshAllUi();
        }

        private void RefreshAllUi()
        {
            for (int i = 0; i < _styleTiles.Length; i++) _styleTiles[i].Selected = i == _themeIndex;
            PosterDocument doc = _documents[_themeIndex];
            if (_pageIndex >= doc.PageCount) _pageIndex = doc.PageCount - 1;
            RefreshPreview();
            RefreshSelectorState();
            UpdateNavigationButtons();
            _taglineLabel.Text = _themes[_themeIndex].Name + " · " + _themes[_themeIndex].Tagline;
            _saveButton.Text = doc.PageCount > 1
                ? string.Format(CultureInfo.InvariantCulture, "保存整套（{0} 张）", doc.PageCount)
                : "保存图片";
            _saveButton.AccessibleName = doc.PageCount > 1 ? "保存整套诗卡图片" : "保存图片";
            _saveButton.AccessibleDescription = doc.PageCount > 1
                ? string.Format(CultureInfo.InvariantCulture, "把这首诗的 {0} 张诗卡全部保存为 PNG。", doc.PageCount)
                : "把当前诗卡保存为 PNG 图片。";
        }

        private void RefreshPreview()
        {
            PosterDocument doc = _documents[_themeIndex];
            Bitmap next = PosterRenderer.Render(doc, _pageIndex);
            Bitmap old = _previewBitmap;
            _previewBitmap = next;
            string summary = string.Format(CultureInfo.InvariantCulture,
                "诗卡预览：{0}，样式“{1}”，第 {2} / {3} 张。全尺寸 1080 × 1440 像素。",
                doc.Poem.Title, _themes[_themeIndex].Name, _pageIndex + 1, doc.PageCount);
            _preview.SetImage(next, summary);
            if (old != null) old.Dispose();
        }

        private void RefreshSelectorState()
        {
            _previousPoemButton.Enabled = _poemIndex > 0 && !_busy;
            _nextPoemButton.Enabled = _poemIndex < _batch.Poems.Count - 1 && !_busy;
            _poemCombo.Enabled = !_busy;
            _saveButton.Enabled = !_busy;
        }

        private void UpdateNavigationButtons()
        {
            PosterDocument doc = _documents[_themeIndex];
            bool multiple = doc.PageCount > 1;
            _previousPageButton.Visible = true;
            _nextPageButton.Visible = true;
            _previousPageButton.Enabled = !_busy && _pageIndex > 0;
            _nextPageButton.Enabled = !_busy && _pageIndex < doc.PageCount - 1;
            _pageLabel.Text = multiple
                ? string.Format(CultureInfo.InvariantCulture, "第 {0} / {1} 张", _pageIndex + 1, doc.PageCount)
                : "单张诗卡";
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // 打开时把键盘焦点放在第一张样式卡上，方向键/Tab 可直接选择。
            if (_styleTiles != null && _styleTiles.Length > 0) _styleTiles[0].Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Close();
            }
            else if (e.KeyCode == Keys.S && e.Control)
            {
                e.Handled = true;
                if (!_busy) SaveCurrentDocument();
            }
            else if (e.KeyCode == Keys.Left && !(ActiveControl is ComboBox))
            {
                e.Handled = true;
                MovePage(-1);
            }
            else if (e.KeyCode == Keys.Right && !(ActiveControl is ComboBox))
            {
                e.Handled = true;
                MovePage(1);
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (_preview == null || _sideCard == null) return;
            if (ClientSize.Width < 100 || ClientSize.Height < 100) return;
            bool compact = ClientSize.Height < S(650);
            int marginX = S(28);
            int top = compact ? S(82) : S(97);
            int bottom = compact ? S(14) : S(18);
            int gap = S(18);
            int sideWidth = S(400);
            int availableWidth = ClientSize.Width - marginX * 2 - gap;
            if (availableWidth - sideWidth < S(300)) sideWidth = Math.Max(S(340), availableWidth - S(300));
            int previewWidth = availableWidth - sideWidth;
            int contentHeight = ClientSize.Height - top - bottom;
            _preview.SetBounds(marginX, top, previewWidth, contentHeight);
            _sideCard.SetBounds(marginX + previewWidth + gap, top, sideWidth, contentHeight);
            LayoutSideCard();
        }

        private void LayoutSideCard()
        {
            if (_sideCard == null || _poemCombo == null) return;
            int cardWidth = _sideCard.Width;
            int cardHeight = _sideCard.Height;
            if (cardWidth < 50 || cardHeight < 50) return;
            int left = S(20);
            int innerWidth = cardWidth - left * 2;
            bool shortMode = cardHeight < S(505);

            int label1Top = shortMode ? S(9) : S(14);
            int selectorTop = shortMode ? S(25) : S(31);
            int selectorHeight = shortMode ? S(29) : S(31);
            int label2Top = selectorTop + selectorHeight + (shortMode ? S(5) : S(8));
            int tilesTop = label2Top + S(20);
            int tileGapX = S(10);
            int tileGapY = shortMode ? S(6) : S(8);
            int tileWidth = (innerWidth - tileGapX) / 2;
            int tileHeight = shortMode ? S(112) : S(131);

            int smallButtonWidth = shortMode ? S(29) : S(32);
            _selectLabel.SetBounds(left, label1Top, innerWidth, S(17));
            _previousPoemButton.SetBounds(left, selectorTop, smallButtonWidth, selectorHeight);
            _nextPoemButton.SetBounds(left + innerWidth - smallButtonWidth, selectorTop, smallButtonWidth, selectorHeight);
            _poemCombo.SetBounds(left + smallButtonWidth + S(6), selectorTop + S(1),
                innerWidth - smallButtonWidth * 2 - S(12), selectorHeight - S(1));

            _styleLabel.SetBounds(left, label2Top, innerWidth, S(18));
            for (int i = 0; i < _styleTiles.Length; i++)
            {
                int row = i / 2;
                int column = i % 2;
                _styleTiles[i].SetBounds(left + column * (tileWidth + tileGapX), tilesTop + row * (tileHeight + tileGapY),
                    tileWidth, tileHeight);
            }

            int gridBottom = tilesTop + tileHeight * 2 + tileGapY;
            int pageRowTop = gridBottom + (shortMode ? S(6) : S(10));
            int pageRowHeight = S(28);
            int pageButtonWidth = S(29);
            int pageLabelWidth = S(134);
            int pageCenter = left + innerWidth / 2;
            _previousPageButton.SetBounds(pageCenter - pageLabelWidth / 2 - pageButtonWidth - S(4), pageRowTop, pageButtonWidth, pageRowHeight);
            _pageLabel.SetBounds(pageCenter - pageLabelWidth / 2, pageRowTop, pageLabelWidth, pageRowHeight);
            _nextPageButton.SetBounds(pageCenter + pageLabelWidth / 2 + S(4), pageRowTop, pageButtonWidth, pageRowHeight);

            int taglineTop = pageRowTop + pageRowHeight + (shortMode ? S(1) : S(3));
            _taglineLabel.SetBounds(left, taglineTop, innerWidth, S(19));

            int saveHeight = shortMode ? S(42) : S(46);
            int saveTop = cardHeight - (shortMode ? S(12) : S(16)) - saveHeight;
            _saveButton.SetBounds(left, saveTop, innerWidth, saveHeight);

            int statusTop = saveTop - S(24);
            if (statusTop >= taglineTop + S(19) + S(2))
            {
                _statusLabel.Visible = true;
                _statusLabel.SetBounds(left, statusTop, innerWidth, S(20));
            }
            else
            {
                _statusLabel.Visible = false;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Palette.Canvas);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            bool compact = ClientSize.Height < S(650);
            int marginX = S(28);
            int kickerTop = compact ? S(9) : S(14);
            int titleTop = compact ? S(22) : S(31);
            int subtitleTop = compact ? S(53) : S(64);

            PosterText.DrawInRect(graphics, "诗 卡 工 坊   /   POSTER STUDIO", UiFonts.Ui(9f, FontStyle.Bold), Palette.Accent,
                new RectangleF(marginX, kickerTop, S(560), S(18)), StringAlignment.Near);
            PosterText.DrawPoint(graphics, "把这首诗，做成一张海报", UiFonts.Title(21f, FontStyle.Bold), Palette.Ink,
                marginX, titleTop + S(16.5f), StringAlignment.Near);
            PosterText.DrawInRect(graphics, "挑一首诗，选一款样式；保存后直接发。全部在本机生成，不上传任何内容。",
                UiFonts.Ui(9f, FontStyle.Regular), Palette.InkSoft,
                new RectangleF(marginX, subtitleTop, S(680), S(22)), StringAlignment.Near);

            string format = "1080 × 1440   /   PNG";
            Font formatFont = UiFonts.Ui(8.8f, FontStyle.Bold);
            int formatWidth = PaintHelper.MeasureTextWidth(graphics, format, formatFont) + S(28);
            RectangleF pill = new RectangleF(ClientSize.Width - marginX - formatWidth, compact ? S(18) : S(25), formatWidth, S(30));
            PaintHelper.FillRounded(graphics, pill, SF(15f), Palette.PaperSoft);
            PaintHelper.DrawRounded(graphics, pill, SF(15f), Palette.Border, 1f);
            PosterText.DrawCentered(graphics, format, formatFont, Palette.InkSoft, pill);
        }

        private string BuildDefaultFileName(PosterDocument doc)
        {
            string title = SanitizeFileName(doc.Poem.Title);
            if (title.Length > 24) title = title.Substring(0, 24);
            return "浮辞诗卡_" + title + "_" + _themes[_themeIndex].Name + ".png";
        }

        private static string SanitizeFileName(string text)
        {
            if (string.IsNullOrEmpty(text)) return "无题";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool bad = c == ' ' || c == '\t' || c == '\r' || c == '\n' || Array.IndexOf(invalid, c) >= 0;
                builder.Append(bad ? '_' : c);
            }

            string result = builder.ToString().Trim('_', '.');
            return result.Length == 0 ? "无题" : result;
        }

        private void SaveCurrentDocument()
        {
            if (_busy) return;
            PosterDocument doc = _documents[_themeIndex];
            int pageCount = doc.PageCount;
            string defaultName = BuildDefaultFileName(doc);
            string chosenPath;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = pageCount > 1 ? "保存整套诗卡（按 _01、_02… 编号）" : "保存诗卡图片";
                dialog.Filter = "PNG 图片 (*.png)|*.png";
                dialog.FilterIndex = 1;
                dialog.DefaultExt = "png";
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.CheckPathExists = true;
                dialog.ValidateNames = true;
                dialog.RestoreDirectory = true;
                dialog.FileName = defaultName;
                if (!string.IsNullOrEmpty(_defaultOutputDirectory) && Directory.Exists(_defaultOutputDirectory))
                {
                    dialog.InitialDirectory = _defaultOutputDirectory;
                }
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                chosenPath = dialog.FileName;
            }

            List<string> paths = new List<string>();
            if (pageCount == 1)
            {
                paths.Add(chosenPath);
            }
            else
            {
                string directory = Path.GetDirectoryName(chosenPath);
                string stem = Path.GetFileNameWithoutExtension(chosenPath);
                for (int p = 0; p < pageCount; p++)
                {
                    paths.Add(Path.Combine(directory, stem + "_" + (p + 1).ToString("00", CultureInfo.InvariantCulture) + ".png"));
                }

                bool anyExists = false;
                for (int p = 0; p < paths.Count; p++) if (File.Exists(paths[p])) { anyExists = true; break; }
                if (anyExists)
                {
                    DialogResult overwrite = MessageBox.Show(this,
                        "目标位置已经有同名诗卡（按 _01、_02… 编号）。\r\n要覆盖它们吗？",
                        "浮辞", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                    if (overwrite != DialogResult.Yes) return;
                }
            }

            _busy = true;
            RefreshSelectorState();
            UpdateNavigationButtons();
            SetOtherControlsEnabled(false);
            Cursor previousCursor = Cursor;
            Cursor = Cursors.WaitCursor;
            _statusLabel.ForeColor = Palette.InkSoft;
            _statusLabel.Text = pageCount > 1 ? "正在保存整套诗卡…" : "正在保存图片…";
            Application.DoEvents();
            try
            {
                for (int p = 0; p < pageCount; p++)
                {
                    using (Bitmap bitmap = PosterRenderer.Render(doc, p))
                    {
                        PosterRenderer.SavePng(bitmap, paths[p]);
                    }
                }

                string notice;
                if (pageCount == 1)
                {
                    notice = "已保存 1 张图片：" + Path.GetFileName(paths[0]);
                    _resultNotice = "已保存诗卡 · " + Path.GetFileName(paths[0]);
                }
                else
                {
                    notice = string.Format(CultureInfo.InvariantCulture, "已保存整套共 {0} 张，文件名以 _01、_02… 结尾。", pageCount);
                    _resultNotice = string.Format(CultureInfo.InvariantCulture, "已保存整套诗卡 · {0} 张", pageCount);
                }

                _statusLabel.ForeColor = Palette.Moss;
                _statusLabel.Text = notice;
                _statusLabel.AccessibleName = notice;
            }
            catch (Exception exception)
            {
                _statusLabel.ForeColor = Palette.AccentDark;
                _statusLabel.Text = "保存没有成功，请换个位置再试。";
                MessageBox.Show(this, "诗卡没有保存成功。\r\n\r\n" + exception.Message + "\r\n\r\n可以在主界面「设置」里选择一个可写输出文件夹，或换一个文件夹再试；预览不会丢失。",
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                Cursor = previousCursor;
                _busy = false;
                SetOtherControlsEnabled(true);
                RefreshSelectorState();
                UpdateNavigationButtons();
            }
        }

        private void SetOtherControlsEnabled(bool enabled)
        {
            _poemCombo.Enabled = enabled;
            _previousPoemButton.Enabled = enabled && _poemIndex > 0;
            _nextPoemButton.Enabled = enabled && _poemIndex < _batch.Poems.Count - 1;
            for (int i = 0; i < _styleTiles.Length; i++) _styleTiles[i].Enabled = enabled;
            _saveButton.Enabled = enabled;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_thumbnailBitmaps != null)
                {
                    for (int i = 0; i < _thumbnailBitmaps.Length; i++)
                    {
                        if (_thumbnailBitmaps[i] != null)
                        {
                            _thumbnailBitmaps[i].Dispose();
                            _thumbnailBitmaps[i] = null;
                        }
                    }
                }

                if (_previewBitmap != null)
                {
                    _previewBitmap.Dispose();
                    _previewBitmap = null;
                }
            }

            base.Dispose(disposing);
        }
    }
}
