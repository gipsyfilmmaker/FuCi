using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using FuCi.Core;
using FuCi.Desktop.Controls;
using FuCi.Desktop.Posters;

namespace FuCi.Desktop
{
    /// <summary>
    /// 扩充词库：上传本地文档提取名词，或导入名词猎手导出的清单；勾选后加入自选词库。
    /// 所有解析在本机完成，只有用户点“完成”时才会写入自选词库文件。
    /// </summary>
    internal sealed class LexiconDialog : Form
    {
        private const int AutoCheckCount = 60;

        private readonly string _storePath;
        private readonly string _initialSignature;
        private readonly List<CustomWord> _draftWords;

        private CardPanel _candidatesCard;
        private CardPanel _customCard;
        private Label _candidateTitle;
        private Label _checkedLabel;
        private ListView _candidateList;
        private PillButton _selectHighButton;
        private PillButton _clearChecksButton;
        private PillButton _addSelectedButton;
        private Label _customTitle;
        private Label _customSummaryLabel;
        private Label _manualHintLabel;
        private TextBox _manualInput;
        private PillButton _manualAddButton;
        private ListBox _customList;
        private PillButton _removeButton;
        private PillButton _clearCustomButton;
        private PillButton _uploadButton;
        private PillButton _importButton;
        private Label _resultInfoLabel;
        private Label _footerHintLabel;
        private PillButton _cancelButton;
        private PillButton _finishButton;
        private ToolTip _toolTip;

        private bool _busy;
        private bool _suppressItemCheck;

        public LexiconDialog(IList<CustomWord> initialWords, string storePath)
        {
            _storePath = storePath;
            _draftWords = new List<CustomWord>();
            if (initialWords != null)
            {
                for (int i = 0; i < initialWords.Count; i++)
                {
                    CustomWord word = initialWords[i];
                    if (word == null) continue;
                    if (!LexiconData.IsValidCustomWord(word.Text)) continue;
                    if (LexiconData.Builtin.ContainsBuiltin(word.Text)) continue;
                    _draftWords.Add(new CustomWord(word.Text, word.Count, word.Source));
                }
            }

            _initialSignature = BuildSignature(_draftWords);
            ConfigureWindow();
            BuildControls();
            SizeForScreen();
            RefreshDraftUi();
            UpdateCandidateCounts();
            UpdateButtonStates();
            _resultInfoLabel.Text = "还没有上传文档。可以上传文档，或导入名词猎手清单。";
        }

        public IList<CustomWord> Words
        {
            get
            {
                List<CustomWord> copy = new List<CustomWord>(_draftWords);
                return copy;
            }
        }

        public bool Changed
        {
            get { return BuildSignature(_draftWords) != _initialSignature; }
        }

        private static int S(float value) { return UiScale.S(value); }
        private static float SF(float value) { return UiScale.SF(value); }

        private static string BuildSignature(IList<CustomWord> words)
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < words.Count; i++)
            {
                parts.Add(words[i].Text + "\u0001" + words[i].Count.ToString(CultureInfo.InvariantCulture) + "\u0001" + (words[i].Source ?? string.Empty));
            }

            parts.Sort(StringComparer.Ordinal);
            return string.Join("\u0002", parts.ToArray());
        }

        private void ConfigureWindow()
        {
            Text = "扩充词库 · 浮辞";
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
            ClientSize = new Size(S(980), S(660));
        }

        private void SizeForScreen()
        {
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int chromeWidth = Width - ClientSize.Width;
            int chromeHeight = Height - ClientSize.Height;
            int targetWidth = Math.Min(S(980), workArea.Width - S(18));
            int targetHeight = Math.Min(S(660), workArea.Height - chromeHeight - S(8));
            if (targetHeight < S(500)) targetHeight = Math.Max(S(460), workArea.Height - chromeHeight - S(4));
            ClientSize = new Size(Math.Max(S(760), targetWidth), Math.Max(S(460), targetHeight));
            MinimumSize = new Size(Width, Height);
        }

        private static PillButton MakeButton(string text, string accessibleName, int preset)
        {
            PillButton button = new PillButton();
            button.Text = text;
            button.Font = UiFonts.Ui(9f, FontStyle.Bold);
            button.CornerRadius = 8f;
            button.BorderWidth = 1f;
            button.AccessibleName = accessibleName;
            if (preset == 1)
            {
                button.Font = UiFonts.Ui(9f, FontStyle.Bold);
                button.FillColor = Palette.Moss;
                button.HoverFillColor = Palette.MossDark;
                button.PressedFillColor = Palette.MossDark;
                button.TextColor = Palette.Cream;
                button.BorderColor = Palette.Moss;
                button.BorderWidth = 0f;
                button.DisabledFillColor = PaintHelper.Mix(Palette.Moss, Palette.Paper, 0.55f);
                button.DisabledTextColor = Palette.Cream;
                button.DisabledBorderColor = Palette.Moss;
            }
            else if (preset == 2)
            {
                button.FillColor = Palette.PaperSoft;
                button.HoverFillColor = Palette.AccentSoft;
                button.PressedFillColor = Palette.Track;
                button.TextColor = Palette.Ink;
                button.BorderColor = Palette.Border;
                button.DisabledFillColor = Palette.PaperSoft;
                button.DisabledTextColor = Palette.DisabledText;
                button.DisabledBorderColor = Palette.BorderSoft;
            }
            else if (preset == 3)
            {
                button.FillColor = Palette.Accent;
                button.HoverFillColor = Palette.AccentDark;
                button.PressedFillColor = Palette.AccentDark;
                button.TextColor = Palette.Cream;
                button.BorderColor = Palette.Accent;
                button.BorderWidth = 0f;
                button.DisabledFillColor = PaintHelper.Mix(Palette.Accent, Palette.Paper, 0.55f);
                button.DisabledTextColor = Palette.Cream;
                button.DisabledBorderColor = Palette.Accent;
            }
            else if (preset == 4)
            {
                button.FillColor = Palette.Paper;
                button.HoverFillColor = Palette.PaperSoft;
                button.PressedFillColor = Palette.Track;
                button.TextColor = Palette.InkSoft;
                button.BorderColor = Palette.Border;
                button.DisabledFillColor = Palette.Paper;
                button.DisabledTextColor = Palette.DisabledText;
                button.DisabledBorderColor = Palette.BorderSoft;
            }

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
            label.Padding = Padding.Empty;
            label.Margin = Padding.Empty;
            return label;
        }

        private void BuildControls()
        {
            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 350;
            _toolTip.AutoPopDelay = 8000;
            _toolTip.ShowAlways = true;

            _uploadButton = MakeButton("上传文档…", "上传文档提取名词", 1);
            _uploadButton.BackColor = Palette.Canvas;
            _uploadButton.Click += UploadDocumentsClicked;
            _toolTip.SetToolTip(_uploadButton, "选择 TXT、Markdown、Word、PPT、Excel、HTML、EPUB 等本地文档，可多选。");

            _importButton = MakeButton("导入名词猎手清单…", "导入名词猎手导出的名词清单", 2);
            _importButton.BackColor = Palette.Canvas;
            _importButton.Click += ImportNounHunterClicked;
            _toolTip.SetToolTip(_importButton, "读取名词猎手导出的 .txt / .csv / .xlsx 清单，把其中的中文名词接入词库。");

            _resultInfoLabel = new Label();
            _resultInfoLabel.AutoSize = false;
            _resultInfoLabel.BackColor = Palette.Canvas;
            _resultInfoLabel.ForeColor = Palette.InkSoft;
            _resultInfoLabel.Font = UiFonts.Ui(8.8f, FontStyle.Regular);
            _resultInfoLabel.TextAlign = ContentAlignment.MiddleLeft;
            _resultInfoLabel.AutoEllipsis = true;

            _candidatesCard = new CardPanel();
            _candidatesCard.FillColor = Palette.Paper;
            _candidatesCard.BorderColor = Palette.Border;
            _candidateTitle = MakeLabel("候选名词", 15f, FontStyle.Bold, Palette.Ink);
            _candidateTitle.Font = UiFonts.Title(15f, FontStyle.Bold);
            _candidateTitle.TextAlign = ContentAlignment.MiddleLeft;
            _checkedLabel = MakeLabel(string.Empty, 8.4f, FontStyle.Regular, Palette.InkSoft);
            _checkedLabel.TextAlign = ContentAlignment.MiddleRight;

            _candidateList = new ListView();
            _candidateList.View = View.Details;
            _candidateList.CheckBoxes = true;
            _candidateList.FullRowSelect = true;
            _candidateList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _candidateList.MultiSelect = true;
            _candidateList.HideSelection = false;
            _candidateList.ShowItemToolTips = true;
            _candidateList.BorderStyle = BorderStyle.FixedSingle;
            _candidateList.BackColor = Palette.Paper;
            _candidateList.ForeColor = Palette.Ink;
            _candidateList.Font = UiFonts.Ui(9f, FontStyle.Regular);
            _candidateList.AccessibleName = "候选名词列表";
            _candidateList.AccessibleDescription = "勾选想加入词库的名词。默认勾选出现次数较多的高频词。";
            _candidateList.Columns.Add("名词", S(280), HorizontalAlignment.Left);
            _candidateList.Columns.Add("类型", S(84), HorizontalAlignment.Left);
            _candidateList.Columns.Add("次数", S(58), HorizontalAlignment.Right);
            _candidateList.Columns.Add("来源", S(88), HorizontalAlignment.Left);
            _candidateList.ItemChecked += delegate(object sender, ItemCheckedEventArgs e)
            {
                if (!_suppressItemCheck) UpdateCandidateCounts();
            };

            _selectHighButton = MakeButton("勾选高频", "勾选高频候选词", 2);
            _selectHighButton.Font = UiFonts.Ui(8.5f, FontStyle.Bold);
            _selectHighButton.Click += delegate { CheckHighFrequency(); };
            _clearChecksButton = MakeButton("全部取消", "取消勾选全部候选词", 2);
            _clearChecksButton.Font = UiFonts.Ui(8.5f, FontStyle.Bold);
            _clearChecksButton.Click += delegate { SetAllChecks(false); };
            _addSelectedButton = MakeButton("加入词库  →", "把勾选的候选词加入我的词库", 3);
            _addSelectedButton.Click += delegate { AddSelectedCandidates(); };
            _toolTip.SetToolTip(_addSelectedButton, "把已勾选的候选词放进右侧「我的词库」。点“完成”后才写入本机词库。");

            _customCard = new CardPanel();
            _customCard.FillColor = Palette.Paper;
            _customCard.BorderColor = Palette.Border;
            _customTitle = MakeLabel("我的词库", 15f, FontStyle.Bold, Palette.Ink);
            _customTitle.Font = UiFonts.Title(15f, FontStyle.Bold);
            _customTitle.TextAlign = ContentAlignment.MiddleLeft;
            _customSummaryLabel = MakeLabel(string.Empty, 8.4f, FontStyle.Regular, Palette.InkSoft);
            _customSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;

            _manualHintLabel = MakeLabel("手动加词（2–6 个汉字，可用空格分隔）", 8.1f, FontStyle.Regular, Palette.InkSoft);
            _manualHintLabel.TextAlign = ContentAlignment.MiddleLeft;
            _manualInput = new TextBox();
            _manualInput.BorderStyle = BorderStyle.FixedSingle;
            _manualInput.BackColor = Palette.PaperSoft;
            _manualInput.ForeColor = Palette.Ink;
            _manualInput.Font = UiFonts.Ui(9.2f, FontStyle.Regular);
            _manualInput.AccessibleName = "手动添加词条";
            _manualInput.AccessibleDescription = "输入 2 到 6 个汉字的词，多个词可用空格分隔，然后点“加词”。";
            _manualInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    AddManualWords();
                }
            };
            _manualAddButton = MakeButton("加词", "加入手动输入的词", 2);
            _manualAddButton.Font = UiFonts.Ui(8.6f, FontStyle.Bold);
            _manualAddButton.Click += delegate { AddManualWords(); };

            _customList = new ListBox();
            _customList.BorderStyle = BorderStyle.FixedSingle;
            _customList.BackColor = Palette.Paper;
            _customList.ForeColor = Palette.Ink;
            _customList.Font = UiFonts.Ui(9.2f, FontStyle.Regular);
            _customList.IntegralHeight = false;
            _customList.SelectionMode = SelectionMode.MultiExtended;
            _customList.AccessibleName = "我的自选词列表";
            _customList.AccessibleDescription = "当前自选词。选中后可点“移除所选”，点“完成”后生效。";
            _customList.SelectedIndexChanged += delegate { UpdateButtonStates(); };

            _removeButton = MakeButton("移除所选", "移除选中的自选词", 2);
            _removeButton.Font = UiFonts.Ui(8.5f, FontStyle.Bold);
            _removeButton.Click += delegate { RemoveSelectedCustomWords(); };
            _clearCustomButton = MakeButton("清空自选", "清空全部自选词", 4);
            _clearCustomButton.Font = UiFonts.Ui(8.5f, FontStyle.Bold);
            _clearCustomButton.Click += delegate { ClearCustomWords(); };

            _footerHintLabel = new Label();
            _footerHintLabel.AutoSize = false;
            _footerHintLabel.BackColor = Palette.Canvas;
            _footerHintLabel.ForeColor = Palette.InkSoft;
            _footerHintLabel.Font = UiFonts.Ui(8.7f, FontStyle.Regular);
            _footerHintLabel.TextAlign = ContentAlignment.MiddleLeft;
            _footerHintLabel.AutoEllipsis = true;
            _footerHintLabel.Text = "点“完成”后保存到本机词库，下一炉诗生效；文档原文不会保存。";
            _footerHintLabel.AccessibleName = "提示：点完成后保存到本机词库，下一炉诗生效；文档原文不会保存。";

            _cancelButton = MakeButton("取消", "取消并关闭", 2);
            _cancelButton.BackColor = Palette.Canvas;
            _cancelButton.Font = UiFonts.Ui(9.5f, FontStyle.Bold);
            _cancelButton.Click += delegate { Close(); };
            _finishButton = MakeButton("完成", "保存词库并关闭", 3);
            _finishButton.BackColor = Palette.Canvas;
            _finishButton.Font = UiFonts.Ui(9.8f, FontStyle.Bold);
            _finishButton.Click += delegate { FinishDialog(); };

            _candidatesCard.Controls.Add(_candidateTitle);
            _candidatesCard.Controls.Add(_checkedLabel);
            _candidatesCard.Controls.Add(_candidateList);
            _candidatesCard.Controls.Add(_selectHighButton);
            _candidatesCard.Controls.Add(_clearChecksButton);
            _candidatesCard.Controls.Add(_addSelectedButton);

            _customCard.Controls.Add(_customTitle);
            _customCard.Controls.Add(_customSummaryLabel);
            _customCard.Controls.Add(_manualHintLabel);
            _customCard.Controls.Add(_manualInput);
            _customCard.Controls.Add(_manualAddButton);
            _customCard.Controls.Add(_customList);
            _customCard.Controls.Add(_removeButton);
            _customCard.Controls.Add(_clearCustomButton);

            Controls.Add(_candidatesCard);
            Controls.Add(_customCard);
            Controls.Add(_uploadButton);
            Controls.Add(_importButton);
            Controls.Add(_resultInfoLabel);
            Controls.Add(_footerHintLabel);
            Controls.Add(_cancelButton);
            Controls.Add(_finishButton);
            _uploadButton.TabIndex = 0;
            _importButton.TabIndex = 1;
            _candidateList.TabIndex = 2;
            _selectHighButton.TabIndex = 3;
            _clearChecksButton.TabIndex = 4;
            _addSelectedButton.TabIndex = 5;
            _manualInput.TabIndex = 6;
            _manualAddButton.TabIndex = 7;
            _customList.TabIndex = 8;
            _removeButton.TabIndex = 9;
            _clearCustomButton.TabIndex = 10;
            _cancelButton.TabIndex = 11;
            _finishButton.TabIndex = 12;
            FormClosed += delegate { _toolTip.Dispose(); };
        }

        private void RefreshDraftUi()
        {
            _draftWords.Sort(delegate(CustomWord left, CustomWord right)
            {
                int byCount = right.Count.CompareTo(left.Count);
                if (byCount != 0) return byCount;
                return string.CompareOrdinal(left.Text, right.Text);
            });

            _customList.BeginUpdate();
            try
            {
                _customList.Items.Clear();
                for (int i = 0; i < _draftWords.Count; i++)
                {
                    CustomWord word = _draftWords[i];
                    _customList.Items.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}    ×{1}  ·  {2}", word.Text, word.Count, word.Source));
                }
            }
            finally
            {
                _customList.EndUpdate();
            }

            _customSummaryLabel.Text = string.Format(CultureInfo.InvariantCulture,
                "内置 {0:N0} 词  ·  自选 {1} / {2}", LexiconData.Builtin.BuiltinUniqueWordCount, _draftWords.Count, CustomLexiconStore.MaxCustomWords);
            UpdateCandidateCounts();
            UpdateButtonStates();
        }

        private void UpdateCandidateCounts()
        {
            int checkedCount = 0;
            for (int i = 0; i < _candidateList.Items.Count; i++)
            {
                if (_candidateList.Items[i].Checked) checkedCount++;
            }

            int remaining = Math.Max(0, CustomLexiconStore.MaxCustomWords - _draftWords.Count);
            _checkedLabel.Text = string.Format(CultureInfo.InvariantCulture,
                "已勾选 {0} 个 · 还可收录 {1} 个", checkedCount, remaining);
            _checkedLabel.ForeColor = checkedCount > remaining ? Palette.AccentDark : Palette.InkSoft;
            UpdateButtonStates();
        }

        private void UpdateButtonStates()
        {
            bool hasCandidates = _candidateList != null && _candidateList.Items.Count > 0;
            _uploadButton.Enabled = !_busy;
            _importButton.Enabled = !_busy;
            _finishButton.Enabled = !_busy;
            _cancelButton.Enabled = true;
            _manualAddButton.Enabled = !_busy;
            _manualInput.Enabled = !_busy;
            _selectHighButton.Enabled = !_busy && hasCandidates;
            _clearChecksButton.Enabled = !_busy && hasCandidates;
            _addSelectedButton.Enabled = !_busy && hasCandidates;
            _removeButton.Enabled = !_busy && _draftWords.Count > 0 && _customList.SelectedIndices.Count > 0;
            _clearCustomButton.Enabled = !_busy && _draftWords.Count > 0;
        }

        private void SetBusy(bool busy, string message)
        {
            _busy = busy;
            UseWaitCursor = busy;
            if (!string.IsNullOrEmpty(message)) _resultInfoLabel.Text = message;
            UpdateButtonStates();
        }

        private HashSet<string> BuildExistingSet()
        {
            HashSet<string> existing = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _draftWords.Count; i++) existing.Add(_draftWords[i].Text);
            return existing;
        }

        private List<ExtractedNoun> FilterCandidates(IList<ExtractedNoun> raw)
        {
            List<ExtractedNoun> filtered = new List<ExtractedNoun>();
            if (raw == null) return filtered;
            HashSet<string> blocked = BuildExistingSet();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < raw.Count; i++)
            {
                ExtractedNoun item = raw[i];
                if (item == null) continue;
                string text = item.Text == null ? string.Empty : item.Text.Trim();
                if (!LexiconData.IsValidCustomWord(text)) continue;
                if (LexiconData.Builtin.ContainsBuiltin(text)) continue;
                if (blocked.Contains(text)) continue;
                if (!seen.Add(text)) continue;
                filtered.Add(new ExtractedNoun(text, item.Count, item.TypeName, item.DocumentCount, item.Source));
            }

            filtered.Sort(delegate(ExtractedNoun left, ExtractedNoun right)
            {
                int byCount = right.Count.CompareTo(left.Count);
                if (byCount != 0) return byCount;
                int byLength = right.Text.Length.CompareTo(left.Text.Length);
                if (byLength != 0) return byLength;
                return string.CompareOrdinal(left.Text, right.Text);
            });
            return filtered;
        }

        private void PopulateCandidates(IList<ExtractedNoun> candidates)
        {
            _suppressItemCheck = true;
            _candidateList.BeginUpdate();
            try
            {
                _candidateList.Items.Clear();
                for (int i = 0; i < candidates.Count; i++)
                {
                    ExtractedNoun candidate = candidates[i];
                    ListViewItem item = new ListViewItem(new string[]
                    {
                        candidate.Text,
                        candidate.TypeName,
                        candidate.Count.ToString("N0", CultureInfo.InvariantCulture),
                        candidate.Source
                    });
                    item.Tag = candidate;
                    item.UseItemStyleForSubItems = true;
                    item.ToolTipText = string.Format(CultureInfo.InvariantCulture,
                        "{0} · {1} · 出现 {2} 次 · 来自 {3} 个文档/文件", candidate.Text, candidate.TypeName, candidate.Count, Math.Max(1, candidate.DocumentCount));
                    _candidateList.Items.Add(item);
                }

                int autoCheck = Math.Min(AutoCheckCount, _candidateList.Items.Count);
                for (int i = 0; i < autoCheck; i++) _candidateList.Items[i].Checked = true;
            }
            finally
            {
                _candidateList.EndUpdate();
                _suppressItemCheck = false;
            }

            UpdateCandidateCounts();
        }

        private async void UploadDocumentsClicked(object sender, EventArgs e)
        {
            if (_busy) return;
            string[] files;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "选择文档（可多选）";
                dialog.Filter = DocumentTextReader.FileDialogFilter;
                dialog.FilterIndex = 1;
                dialog.Multiselect = true;
                dialog.CheckFileExists = true;
                dialog.RestoreDirectory = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                files = dialog.FileNames;
            }

            if (files == null || files.Length == 0) return;
            SetBusy(true, string.Format(CultureInfo.InvariantCulture, "正在本地读取 {0} 个文档并找出名词…", files.Length));
            try
            {
                HashSet<string> existing = BuildExistingSet();
                NounExtractionResult result = await Task.Run(delegate
                {
                    return NounExtractor.ExtractFiles(files, existing, NounExtractor.DefaultMaxCandidates, System.Threading.CancellationToken.None);
                });
                if (IsDisposed) return;

                List<ExtractedNoun> candidates = FilterCandidates(result.Candidates);
                PopulateCandidates(candidates);
                string summary = string.Format(CultureInfo.InvariantCulture,
                    "已读 {0} 个文档（{1:N0} 汉字）· 找到 {2:N0} 个候选名词",
                    result.Documents.Count - result.FailedFileCount, result.TotalCharacters, result.TextCandidateCount);
                if (result.FailedFileCount > 0) summary += " · 失败 " + result.FailedFileCount + " 个";
                if (result.TextCandidateCount > candidates.Count)
                {
                    summary += " · 其中 " + (result.TextCandidateCount - candidates.Count) + " 个已在词库";
                }

                _resultInfoLabel.Text = summary;
                if (candidates.Count == 0 && result.FailedFileCount == 0)
                {
                    MessageBox.Show(this, "没有发现可以新加入的候选名词。\r\n\r\n可能文档里的词都已经在词库中，或内容里没有可识别的中文名词。",
                        "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                ShowExtractionDiagnostics(result);
            }
            catch (Exception exception)
            {
                if (!IsDisposed)
                {
                    _resultInfoLabel.Text = "读取没有完成，请查看提示。";
                    MessageBox.Show(this, "读取文档时遇到问题。\r\n\r\n" + exception.Message, "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                if (!IsDisposed) SetBusy(false, null);
            }
        }

        private void ShowExtractionDiagnostics(NounExtractionResult result)
        {
            List<string> notes = new List<string>();
            for (int i = 0; i < result.Documents.Count; i++)
            {
                DocumentExtractionSummary doc = result.Documents[i];
                if (doc.Failed) notes.Add("· " + doc.FileName + "：" + doc.Error);
            }

            for (int i = 0; i < result.Warnings.Count; i++) notes.Add("· " + result.Warnings[i]);
            if (notes.Count == 0) return;
            if (notes.Count > 7)
            {
                int more = notes.Count - 7;
                notes.RemoveRange(7, more);
                notes.Add("……另有 " + more + " 条提示。");
            }

            MessageBox.Show(this, "有文件未能读取，或需要留意：\r\n\r\n" + string.Join("\r\n", notes.ToArray()),
                "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private async void ImportNounHunterClicked(object sender, EventArgs e)
        {
            if (_busy) return;
            string path;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "选择名词猎手导出的清单";
                dialog.Filter = "名词猎手清单 (*.txt;*.csv;*.xlsx;*.xlsm)|*.txt;*.csv;*.xlsx;*.xlsm|文本清单 (*.txt)|*.txt|CSV 清单 (*.csv)|*.csv|Excel 清单 (*.xlsx;*.xlsm)|*.xlsx;*.xlsm";
                dialog.FilterIndex = 1;
                dialog.Multiselect = false;
                dialog.CheckFileExists = true;
                dialog.RestoreDirectory = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                path = dialog.FileName;
            }

            SetBusy(true, "正在读取名词猎手清单…");
            try
            {
                IList<ExtractedNoun> raw = await Task.Run(delegate { return NounHunterListImporter.ImportFile(path); });
                if (IsDisposed) return;
                List<ExtractedNoun> candidates = FilterCandidates(raw);
                PopulateCandidates(candidates);
                _resultInfoLabel.Text = string.Format(CultureInfo.InvariantCulture,
                    "已导入名词猎手清单（{0}）· 候选 {1:N0} 个新词", Path.GetFileName(path), candidates.Count);
                if (candidates.Count == 0)
                {
                    MessageBox.Show(this, "这份清单里没有新的可收录词条。\r\n\r\n只收录 2–6 个汉字、且尚未在内置或自选词库里的词。",
                        "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception exception)
            {
                if (!IsDisposed)
                {
                    _resultInfoLabel.Text = "名词猎手清单没有导入成功。";
                    MessageBox.Show(this, "这份名词猎手清单没有导入成功。\r\n\r\n" + exception.Message
                        + "\r\n\r\n请确认它是名词猎手导出的 .txt、.csv 或 .xlsx 名词清单。",
                        "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                if (!IsDisposed) SetBusy(false, null);
            }
        }

        private void CheckHighFrequency()
        {
            int remaining = Math.Max(0, CustomLexiconStore.MaxCustomWords - _draftWords.Count);
            _suppressItemCheck = true;
            for (int i = 0; i < _candidateList.Items.Count; i++)
            {
                _candidateList.Items[i].Checked = i < Math.Min(AutoCheckCount, remaining);
            }

            _suppressItemCheck = false;
            UpdateCandidateCounts();
        }

        private void SetAllChecks(bool value)
        {
            _suppressItemCheck = true;
            for (int i = 0; i < _candidateList.Items.Count; i++) _candidateList.Items[i].Checked = value;
            _suppressItemCheck = false;
            UpdateCandidateCounts();
        }

        private void AddSelectedCandidates()
        {
            if (_busy) return;
            int remaining = CustomLexiconStore.MaxCustomWords - _draftWords.Count;
            if (remaining <= 0)
            {
                MessageBox.Show(this, "自选词库已经达到上限 " + CustomLexiconStore.MaxCustomWords + " 个词。\r\n\r\n可以先把不再用的词从右侧「我的词库」移除，再加入新词。",
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<int> checkedIndices = new List<int>();
            for (int i = 0; i < _candidateList.Items.Count; i++)
            {
                if (_candidateList.Items[i].Checked) checkedIndices.Add(i);
            }

            if (checkedIndices.Count == 0)
            {
                MessageBox.Show(this, "还没有勾选候选词。\r\n\r\n在列表左侧的方框里勾选想收录的词，再点「加入词库」。",
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int take = Math.Min(remaining, checkedIndices.Count);
            HashSet<string> already = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _draftWords.Count; i++) already.Add(_draftWords[i].Text);
            int added = 0;
            List<int> removeIndices = new List<int>();
            for (int k = 0; k < take; k++)
            {
                int itemIndex = checkedIndices[k];
                ExtractedNoun candidate = (ExtractedNoun)_candidateList.Items[itemIndex].Tag;
                if (candidate == null || already.Contains(candidate.Text)) continue;
                _draftWords.Add(new CustomWord(candidate.Text, candidate.Count, candidate.Source));
                already.Add(candidate.Text);
                removeIndices.Add(itemIndex);
                added++;
            }

            for (int k = removeIndices.Count - 1; k >= 0; k--) _candidateList.Items.RemoveAt(removeIndices[k]);
            RefreshDraftUi();
            _resultInfoLabel.Text = string.Format(CultureInfo.InvariantCulture,
                "已加入 {0} 个新词；候选列表还剩 {1} 个。", added, _candidateList.Items.Count);
            if (added > 0)
            {
                _resultInfoLabel.ForeColor = Palette.MossDark;
                _toolTip.SetToolTip(_resultInfoLabel, _resultInfoLabel.Text);
            }

            if (checkedIndices.Count > take)
            {
                MessageBox.Show(this, string.Format(CultureInfo.InvariantCulture,
                    "自选词库上限是 {0} 个词，本次先加入了 {1} 个。\r\n\r\n剩余已勾选的词仍留在候选列表里，可以移除旧词后再加入。",
                    CustomLexiconStore.MaxCustomWords, added), "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void AddManualWords()
        {
            if (_busy) return;
            string input = _manualInput.Text;
            if (string.IsNullOrEmpty(input)) return;
            string[] tokens = input.Split(new char[] { ' ', '\t', '\r', '\n', ',', '，', '、', ';', '；' }, StringSplitOptions.RemoveEmptyEntries);
            HashSet<string> existing = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _draftWords.Count; i++) existing.Add(_draftWords[i].Text);
            int added = 0;
            int invalid = 0;
            int existed = 0;
            bool full = false;
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i].Trim();
                if (token.Length == 0) continue;
                if (!LexiconData.IsValidCustomWord(token)) { invalid++; continue; }
                if (LexiconData.Builtin.ContainsBuiltin(token) || existing.Contains(token)) { existed++; continue; }
                if (_draftWords.Count >= CustomLexiconStore.MaxCustomWords) { full = true; break; }
                _draftWords.Add(new CustomWord(token, 1, "手动添加"));
                existing.Add(token);
                added++;
            }

            _manualInput.Text = string.Empty;
            RefreshDraftUi();
            _resultInfoLabel.ForeColor = added > 0 ? Palette.MossDark : Palette.InkSoft;
            if (added > 0)
            {
                _resultInfoLabel.Text = string.Format(CultureInfo.InvariantCulture,
                    "手动加入 {0} 个词{1}{2}", added, existed > 0 ? "，跳过已存在 " + existed + " 个" : string.Empty,
                    invalid > 0 ? "，忽略不合规 " + invalid + " 个" : string.Empty);
            }
            else if (full)
            {
                _resultInfoLabel.Text = "自选词库已满，没有加入新词。";
                MessageBox.Show(this, "自选词库已经达到上限 " + CustomLexiconStore.MaxCustomWords + " 个词，请先移除不用的词。",
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                _resultInfoLabel.Text = "没有加入新词：请输入 2–6 个汉字的词，且不要与已有词重复。";
            }
        }

        private void RemoveSelectedCustomWords()
        {
            if (_busy) return;
            List<int> selected = new List<int>();
            foreach (int index in _customList.SelectedIndices) selected.Add(index);
            if (selected.Count == 0) return;
            selected.Sort();
            for (int i = selected.Count - 1; i >= 0; i--)
            {
                int index = selected[i];
                if (index >= 0 && index < _draftWords.Count) _draftWords.RemoveAt(index);
            }

            RefreshDraftUi();
            _resultInfoLabel.ForeColor = Palette.InkSoft;
            _resultInfoLabel.Text = string.Format(CultureInfo.InvariantCulture, "已移除 {0} 个自选词；点“完成”后生效。", selected.Count);
        }

        private void ClearCustomWords()
        {
            if (_busy || _draftWords.Count == 0) return;
            DialogResult answer = MessageBox.Show(this, "要清空全部自选词吗？\r\n\r\n点击“完成”后才会真正保存清空结果。",
                "浮辞", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;
            _draftWords.Clear();
            RefreshDraftUi();
            _resultInfoLabel.ForeColor = Palette.InkSoft;
            _resultInfoLabel.Text = "自选词已清空；点“完成”后生效。";
        }

        private void FinishDialog()
        {
            if (_busy) return;
            try
            {
                if (Changed)
                {
                    CustomLexiconStore.Save(_storePath, _draftWords);
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, "词库没有保存成功。\r\n\r\n" + exception.Message
                    + "\r\n\r\n词库位置：" + _storePath + "\r\n可以检查文件夹权限后重试；当前勾选不会丢失。",
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && !_busy)
            {
                e.Handled = true;
                Close();
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_uploadButton != null && _uploadButton.CanFocus) _uploadButton.Focus();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (_candidatesCard == null || _uploadButton == null) return;
            if (ClientSize.Width < 120 || ClientSize.Height < 120) return;
            bool compact = ClientSize.Height < S(625);
            int marginX = S(26);
            int toolbarTop = compact ? S(78) : S(91);
            int toolbarHeight = S(34);
            int contentTop = toolbarTop + toolbarHeight + S(10);
            int footerHeight = S(42);
            int footerY = ClientSize.Height - (compact ? S(14) : S(18)) - footerHeight;
            int gap = S(16);

            _uploadButton.SetBounds(marginX, toolbarTop, S(112), toolbarHeight);
            _importButton.SetBounds(marginX + S(112) + S(8), toolbarTop, S(168), toolbarHeight);
            _resultInfoLabel.SetBounds(_importButton.Right + S(12), toolbarTop,
                Math.Max(S(80), ClientSize.Width - marginX - (_importButton.Right + S(12))), toolbarHeight);

            int availableWidth = ClientSize.Width - marginX * 2 - gap;
            int rightWidth = Math.Min(S(286), Math.Max(S(236), (int)Math.Round(availableWidth * 0.31f)));
            int leftWidth = availableWidth - rightWidth;
            int cardsHeight = footerY - S(10) - contentTop;
            _candidatesCard.SetBounds(marginX, contentTop, leftWidth, cardsHeight);
            _customCard.SetBounds(marginX + leftWidth + gap, contentTop, rightWidth, cardsHeight);

            // 左侧候选卡
            int cw = _candidatesCard.Width;
            int ch = _candidatesCard.Height;
            _candidateTitle.SetBounds(S(18), S(10), S(250), S(28));
            _checkedLabel.SetBounds(Math.Max(S(220), cw - S(248)), S(13), S(230), S(23));
            int listTop = S(44);
            int listBottom = S(48);
            int listLeft = S(14);
            int listWidth = cw - listLeft * 2;
            int listHeight = ch - listTop - listBottom;
            _candidateList.SetBounds(listLeft, listTop, listWidth, listHeight);
            int buttonY = ch - S(42);
            int selectW = S(86);
            int clearW = S(86);
            _selectHighButton.SetBounds(listLeft, buttonY, selectW, S(32));
            _clearChecksButton.SetBounds(listLeft + selectW + S(8), buttonY, clearW, S(32));
            _addSelectedButton.SetBounds(cw - listLeft - S(126), buttonY - S(1), S(126), S(34));

            int otherColumns = S(84) + S(58) + S(88) + S(24);
            int wordColumn = Math.Max(S(120), _candidateList.ClientSize.Width - otherColumns);
            if (_candidateList.Columns.Count == 4)
            {
                _candidateList.Columns[0].Width = wordColumn;
                _candidateList.Columns[1].Width = S(84);
                _candidateList.Columns[2].Width = S(58);
                _candidateList.Columns[3].Width = S(88);
            }

            // 右侧“我的词库”卡
            int rw = _customCard.Width;
            int rh = _customCard.Height;
            int inset = S(16);
            int innerWidth = rw - inset * 2;
            _customTitle.SetBounds(inset, S(10), innerWidth, S(28));
            _customSummaryLabel.SetBounds(inset, S(35), innerWidth, S(19));
            _manualHintLabel.SetBounds(inset, S(59), innerWidth, S(17));
            int inputHeight = S(29);
            int addWidth = S(52);
            _manualInput.SetBounds(inset, S(79), innerWidth - addWidth - S(6), inputHeight);
            _manualAddButton.SetBounds(rw - inset - addWidth, S(79), addWidth, inputHeight);
            int customListTop = S(116);
            int customListBottom = S(48);
            _customList.SetBounds(inset, customListTop, innerWidth, rh - customListTop - customListBottom);
            int removeY = rh - S(40);
            _removeButton.SetBounds(inset, removeY, S(108), S(30));
            _clearCustomButton.SetBounds(rw - inset - S(86), removeY, S(86), S(30));

            // 页脚
            _finishButton.SetBounds(ClientSize.Width - marginX - S(112), footerY + S(2), S(112), S(38));
            _cancelButton.SetBounds(_finishButton.Left - S(8) - S(84), footerY + S(2), S(84), S(38));
            _footerHintLabel.SetBounds(marginX, footerY, Math.Max(S(100), _cancelButton.Left - marginX - S(12)), footerHeight);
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
            bool compact = ClientSize.Height < S(625);
            int marginX = S(26);
            int kickerTop = compact ? S(8) : S(13);
            int titleTop = compact ? S(20) : S(28);
            int subtitleTop = compact ? S(48) : S(60);

            PosterText.DrawInRect(graphics, "词 库 扩 充   /   LEXICON GARDEN", UiFonts.Ui(9f, FontStyle.Bold), Palette.Accent,
                new RectangleF(marginX, kickerTop, S(560), S(18)), StringAlignment.Near);
            PosterText.DrawPoint(graphics, "把读过的词，写进诗里", UiFonts.Title(21f, FontStyle.Bold), Palette.Ink,
                marginX, titleTop + S(16f), StringAlignment.Near);
            PosterText.DrawInRect(graphics, "上传文档，在本地挑出名词；选中的词会加入下一炉诗。原文只在本机读取，不会保存或上传。",
                UiFonts.Ui(8.9f, FontStyle.Regular), Palette.InkSoft,
                new RectangleF(marginX, subtitleTop, S(700), S(20)), StringAlignment.Near);

            string badgeText = "本地提取  ·  原文不保存";
            Font badgeFont = UiFonts.Ui(8.8f, FontStyle.Bold);
            int badgeWidth = PaintHelper.MeasureTextWidth(graphics, badgeText, badgeFont) + S(28);
            RectangleF pill = new RectangleF(ClientSize.Width - marginX - badgeWidth, compact ? S(16) : S(24), badgeWidth, S(30));
            PaintHelper.FillRounded(graphics, pill, SF(15f), Palette.PaperSoft);
            PaintHelper.DrawRounded(graphics, pill, SF(15f), Palette.Border, 1f);
            PosterText.DrawCentered(graphics, badgeText, badgeFont, Palette.InkSoft, pill);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _toolTip != null)
            {
                // FormClosed 也会释放；ToolTip.Dispose 可重复调用。
                _toolTip.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
