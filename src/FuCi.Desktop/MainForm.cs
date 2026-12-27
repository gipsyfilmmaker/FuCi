using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using FuCi.Core;
using FuCi.Desktop.Controls;

namespace FuCi.Desktop
{
    internal sealed class MainForm : Form
    {
        private const int WmSetRedraw = 0x000B;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);

        private readonly MosaicPoemGenerator _generator;
        private readonly string _lexiconPath;
        private readonly string _settingsPath;
        private readonly AppSettings _settings;
        private List<CustomWord> _customWords;
        private string _outputDirectory;
        private Masthead _masthead;
        private readonly RecipeCard _recipe;
        private readonly OutputHeader _outputHeader;
        private readonly RichTextBox _poemBox;
        private readonly Panel _readerHost;
        private readonly EmptyState _emptyState;
        private readonly StatsStrip _statsStrip;
        private readonly ToolTip _toolTip;

        private PoemBatch _batch;
        private bool _busy;

        public MainForm()
        {
            _generator = new MosaicPoemGenerator();
            _lexiconPath = CustomLexiconStore.ChooseWritablePath(Application.StartupPath);
            _customWords = new List<CustomWord>(CustomLexiconStore.Load(_lexiconPath));
            _generator.ReplaceCustomWords(_customWords);
            string dataDirectory = Path.GetDirectoryName(_lexiconPath);
            if (string.IsNullOrEmpty(dataDirectory)) dataDirectory = Application.StartupPath;
            _settingsPath = Path.Combine(dataDirectory, "settings.ini");
            _settings = AppSettings.Load(_settingsPath);
            bool outputFallback = false;
            bool lowIntegrity = false;
            _outputDirectory = ExportDirectoryService.ResolveStartupOutput(
                _settings.OutputDirectory, Application.StartupPath, out outputFallback, out lowIntegrity);
            _toolTip = new ToolTip();

            ConfigureWindow();
            _recipe = BuildRecipe();
            _outputHeader = new OutputHeader();
            _outputHeader.Dock = DockStyle.Fill;
            _outputHeader.Margin = Padding.Empty;

            _statsStrip = new StatsStrip();
            _statsStrip.Dock = DockStyle.Fill;
            _statsStrip.Margin = Padding.Empty;

            _poemBox = BuildPoemBox();
            _emptyState = new EmptyState();
            _emptyState.Dock = DockStyle.Fill;
            _emptyState.Margin = Padding.Empty;
            _readerHost = new Panel();
            _readerHost.Dock = DockStyle.Fill;
            _readerHost.Margin = Padding.Empty;
            _readerHost.BackColor = Palette.Paper;
            _readerHost.Padding = new Padding(UiScale.S(0), UiScale.S(8), UiScale.S(10), UiScale.S(3));
            _readerHost.Controls.Add(_poemBox);
            _readerHost.Controls.Add(_emptyState);
            _poemBox.Visible = false;
            _emptyState.BringToFront();
            _readerHost.Resize += delegate { LayoutReader(); };

            BuildRootLayout();
            _recipe.SetLexiconState(_generator.CustomWordCount, _generator.TotalWordCount - _generator.CustomWordCount);
            LayoutReader();
            SizeForCurrentScreen();

            _recipe.GenerateRequested += GenerateRequested;
            _recipe.ParametersChanged += delegate
            {
                if (_batch == null && !_busy)
                {
                    _statsStrip.ShowIdle(_recipe.Count, _recipe.AverageLineLength, _recipe.AveragePoemLength);
                }
            };
            _outputHeader.CopyRequested += delegate { CopyAll(); };
            _outputHeader.ExportRequested += delegate { SaveToFile(); };
            _outputHeader.ImageRequested += delegate { OpenImageExportDialog(); };
            _recipe.LexiconRequested += delegate { OpenLexiconDialog(); };
            _masthead.SettingsRequested += delegate { OpenSettingsDialog(); };

            _toolTip.InitialDelay = 360;
            _toolTip.ReshowDelay = 120;
            _toolTip.AutoPopDelay = 9000;
            _toolTip.ShowAlways = true;
            _recipe.AttachToolTips(_toolTip);
            _outputHeader.AttachToolTips(_toolTip);
            UpdateOutputTooltip();

            _statsStrip.ShowIdle(_recipe.Count, _recipe.AverageLineLength, _recipe.AveragePoemLength);
            if (outputFallback)
            {
                _statsStrip.ShowNotice(lowIntegrity
                    ? "当前为受限启动 · 已自动选用可写输出位置"
                    : "原输出位置不可写 · 已自动改用可写位置");
            }
            _outputHeader.SetContentState(0, false);
            FormClosed += delegate { _toolTip.Dispose(); };
        }

        private void ConfigureWindow()
        {
            Text = "浮辞 · 批量现代诗生成器";
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Palette.Canvas;
            ForeColor = Palette.Ink;
            Font = UiFonts.Ui(9f, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(UiScale.S(1140), UiScale.S(650));
            DoubleBuffered = true;
            KeyPreview = true;
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("FuCi.Desktop.fuchi.ico"))
                {
                    if (stream != null)
                    {
                        Icon = new System.Drawing.Icon(stream);
                    }
                }

                if (Icon == null)
                {
                    Icon extracted = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    if (extracted != null) Icon = extracted;
                }
            }
            catch
            {
                // 图标只是装饰，加载失败不应阻止程序启动。
            }
        }

        private RecipeCard BuildRecipe()
        {
            RecipeCard card = new RecipeCard();
            card.Dock = DockStyle.Fill;
            card.Margin = Padding.Empty;
            return card;
        }

        private RichTextBox BuildPoemBox()
        {
            RichTextBox box = new RichTextBox();
            box.Margin = Padding.Empty;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Palette.Paper;
            box.ForeColor = Palette.Ink;
            box.Font = UiFonts.Body(12f, FontStyle.Regular);
            box.ReadOnly = true;
            box.DetectUrls = false;
            box.ScrollBars = RichTextBoxScrollBars.Vertical;
            box.WordWrap = true;
            box.HideSelection = false;
            box.ShortcutsEnabled = true;
            box.EnableAutoDragDrop = false;
            box.TabStop = true;
            box.AccessibleName = "生成的诗稿";
            box.AccessibleDescription = "当前生成的全部诗稿。只读，可选中后复制；快捷键 Ctrl+A 全选。";
            return box;
        }

        /// <summary>
        /// 宽屏时把诗稿限制在适合阅读的栏宽内并水平居中；窄屏时自动占满可用宽度。
        /// 标题栏、工具按钮与页脚仍横跨整张卡片。
        /// </summary>
        private void LayoutReader()
        {
            if (_readerHost == null || _poemBox == null) return;
            int top = UiScale.S(8);
            int bottom = UiScale.S(3);
            int side = UiScale.S(10);
            int availableWidth = _readerHost.ClientSize.Width - side;
            if (availableWidth < UiScale.S(40)) return;
            int columnWidth = Math.Min(availableWidth, UiScale.S(820));
            int left = (availableWidth - columnWidth) / 2;
            int height = Math.Max(UiScale.S(20), _readerHost.ClientSize.Height - top - bottom);
            _poemBox.SetBounds(left, top, columnWidth, height);
        }

        private void BuildRootLayout()
        {
            SuspendLayout();

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Palette.Canvas;
            root.Margin = Padding.Empty;
            root.Padding = new Padding(UiScale.S(26), UiScale.S(11), UiScale.S(26), UiScale.S(14));
            root.ColumnCount = 1;
            root.RowCount = 2;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiScale.S(58)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _masthead = new Masthead();
            _masthead.Dock = DockStyle.Fill;
            _masthead.Margin = Padding.Empty;
            root.Controls.Add(_masthead, 0, 0);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Palette.Canvas;
            body.Margin = Padding.Empty;
            body.Padding = Padding.Empty;
            body.ColumnCount = 3;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiScale.S(332)));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiScale.S(18)));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            body.Controls.Add(_recipe, 0, 0);
            Panel columnGap = new Panel();
            columnGap.Dock = DockStyle.Fill;
            columnGap.Margin = Padding.Empty;
            columnGap.BackColor = Palette.Canvas;
            body.Controls.Add(columnGap, 1, 0);

            CardPanel outputCard = new CardPanel();
            outputCard.Dock = DockStyle.Fill;
            outputCard.Margin = Padding.Empty;
            outputCard.Padding = new Padding(UiScale.S(22), UiScale.S(14), UiScale.S(17), UiScale.S(12));

            Panel outputInner = new Panel();
            outputInner.Dock = DockStyle.Fill;
            outputInner.Margin = Padding.Empty;
            outputInner.BackColor = Palette.Paper;
            outputCard.Controls.Add(outputInner);

            TableLayoutPanel outputLayout = new TableLayoutPanel();
            outputLayout.Dock = DockStyle.Fill;
            outputLayout.Margin = Padding.Empty;
            outputLayout.Padding = Padding.Empty;
            outputLayout.BackColor = Palette.Paper;
            outputLayout.ColumnCount = 1;
            outputLayout.RowCount = 3;
            outputLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            outputLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UiScale.S(50)));
            outputLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            outputLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UiScale.S(42)));
            outputLayout.Controls.Add(_outputHeader, 0, 0);
            outputLayout.Controls.Add(_readerHost, 0, 1);
            outputLayout.Controls.Add(_statsStrip, 0, 2);
            outputInner.Controls.Add(outputLayout);

            body.Controls.Add(outputCard, 2, 0);
            root.Controls.Add(body, 0, 1);
            Controls.Add(root);

            ResumeLayout(true);
        }

        private void SizeForCurrentScreen()
        {
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(UiScale.S(1140), UiScale.S(650));
            int chromeWidth = Width - ClientSize.Width;
            int chromeHeight = Height - ClientSize.Height;

            int availableWidth = workArea.Width - UiScale.S(22);
            int availableHeight = workArea.Height - chromeHeight - UiScale.S(8);
            int minWidth = Math.Min(UiScale.S(1000), workArea.Width);
            int targetWidth = Math.Max(minWidth, Math.Min(UiScale.S(1140), availableWidth));
            int minimumContentHeight = Math.Min(UiScale.S(590), availableHeight);
            int targetHeight = Math.Max(minimumContentHeight, Math.Min(UiScale.S(650), availableHeight));

            ClientSize = new Size(targetWidth, targetHeight);
            int minimumOuterHeight = Math.Min(UiScale.S(515) + chromeHeight, workArea.Height);
            MinimumSize = new Size(minWidth, minimumOuterHeight);
        }

        private async void GenerateRequested(object sender, EventArgs e)
        {
            await GenerateAsync();
        }

        private async Task GenerateAsync()
        {
            if (_busy) return;
            _busy = true;
            _recipe.SetBusy(true);
            _outputHeader.SetBusy(true);

            GenerationRequest request = new GenerationRequest();
            request.Count = _recipe.Count;
            request.AverageLineLength = _recipe.AverageLineLength;
            request.AveragePoemLength = _recipe.AveragePoemLength;
            request.Seed = null;

            Stopwatch watch = Stopwatch.StartNew();
            try
            {
                PoemBatch batch = await _generator.GenerateAsync(request, CancellationToken.None);
                watch.Stop();
                _batch = batch;
                RenderBatch(batch);
                _outputHeader.SetContentState(batch.Poems.Count, true);
                _statsStrip.ShowBatch(batch, watch.Elapsed);
                _recipe.FocusGenerateButton();
            }
            catch (Exception exception)
            {
                watch.Stop();
                MessageBox.Show(this,
                    "这一炉没有造出来。\r\n\r\n" + exception.Message + "\r\n\r\n当前诗稿未被改动，可以调整参数后再试。",
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                _recipe.SetBusy(false);
                _outputHeader.SetBusy(false);
            }
        }

        private void RenderBatch(PoemBatch batch)
        {
            _emptyState.Visible = false;
            _poemBox.Visible = true;
            _poemBox.BringToFront();
            LayoutReader();

            string rtf = BuildRtf(batch);

            bool redrawSuspended = false;
            if (_poemBox.IsHandleCreated)
            {
                SendMessage(_poemBox.Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
                redrawSuspended = true;
            }

            _poemBox.SuspendLayout();
            try
            {
                // 一次性交给 RichEdit 解析 RTF。逐行 AppendText 在三万行级别会反复排版，
                // 这条路径既保留分级字体，也让最大批次的界面仍然轻快。
                _poemBox.Rtf = rtf;
            }
            finally
            {
                _poemBox.ResumeLayout();
                if (redrawSuspended)
                {
                    SendMessage(_poemBox.Handle, WmSetRedraw, new IntPtr(1), IntPtr.Zero);
                    _poemBox.Invalidate();
                }
            }

            _poemBox.Select(0, 0);
            _poemBox.ScrollToCaret();
        }

        /// <summary>
        /// 生成最小 RTF：四个字体、四个前景色（墨色、灰绿、朱砂、赭金），
        /// 每段以 \par 收束。中文全部用 \uN? 转义，不依赖系统 ANSI 代码页。
        /// </summary>
        private static string BuildRtf(PoemBatch batch)
        {
            StringBuilder builder = new StringBuilder(8192 + batch.TotalCharacters * 12);
            builder.Append("{\\rtf1\\ansi\\ansicpg1252\\deff0{\\fonttbl");
            builder.Append("{\\f0\\froman\\fcharset134 ").Append(UiFonts.BodyFamilyName).Append(";}");
            builder.Append("{\\f1\\froman\\fcharset134 ").Append(UiFonts.TitleFamilyName).Append(";}");
            builder.Append("{\\f2\\fswiss\\fcharset134 ").Append(UiFonts.UiFamilyName).Append(";}");
            builder.Append("{\\f3\\froman\\fcharset0 ").Append(UiFonts.NumberFamilyName).Append(";}");
            builder.Append("}{\\colortbl ;\\red31\\green45\\blue42;\\red82\\green96\\blue89;")
                .Append("\\red176\\green70\\blue46;\\red177\\green145\\blue90;}")
                .Append("\\viewkind4\\uc1 ");

            for (int poemIndex = 0; poemIndex < batch.Poems.Count; poemIndex++)
            {
                Poem poem = batch.Poems[poemIndex];
                string number = (poemIndex + 1).ToString("00", CultureInfo.InvariantCulture);

                // 序号（Georgia 粗体、朱砂）与腔调标签（界面字体、灰绿）在同一段。
                builder.Append("\\pard\\plain\\ql\\f3\\fs17\\b\\cf3 ");
                AppendRtfText(builder, number);
                builder.Append("\\b0\\f2\\fs17\\cf2 ");
                AppendRtfText(builder, "  /  " + poem.StyleName);
                builder.Append("\\par\n");

                AppendRtfParagraph(builder, "《" + poem.Title + "》", 1, 32, true, 1, false);

                for (int lineIndex = 0; lineIndex < poem.Lines.Count; lineIndex++)
                {
                    PoemLine line = poem.Lines[lineIndex];
                    AppendRtfParagraph(builder, line.Text, 0, 25, false, 1, false);
                    if (line.EndsStanza && lineIndex < poem.Lines.Count - 1)
                    {
                        AppendRtfParagraph(builder, string.Empty, 0, 25, false, 1, false);
                    }
                }

                if (poemIndex < batch.Poems.Count - 1)
                {
                    AppendRtfParagraph(builder, string.Empty, 0, 25, false, 1, false);
                    AppendRtfParagraph(builder, "·   ·   ·", 3, 19, false, 4, true);
                    AppendRtfParagraph(builder, string.Empty, 0, 25, false, 1, false);
                }
            }

            builder.Append('}');
            return builder.ToString();
        }

        private static void AppendRtfParagraph(StringBuilder builder, string text, int fontIndex, int halfPoints,
            bool bold, int colorIndex, bool centered)
        {
            builder.Append("\\pard\\plain\\").Append(centered ? "qc" : "ql");
            builder.Append("\\f").Append(fontIndex).Append("\\fs").Append(halfPoints);
            builder.Append(bold ? "\\b" : "\\b0");
            builder.Append("\\cf").Append(colorIndex).Append(' ');
            AppendRtfText(builder, text);
            builder.Append("\\par\n");
        }

        private static void AppendRtfText(StringBuilder builder, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char character = text[i];
                if (character == '\r') continue;
                if (character == '\n')
                {
                    builder.Append("\\par ");
                    continue;
                }

                if (character == '\\' || character == '{' || character == '}')
                {
                    builder.Append('\\').Append(character);
                }
                else if (character < 128)
                {
                    builder.Append(character);
                }
                else
                {
                    builder.Append("\\u").Append(((short)character).ToString(CultureInfo.InvariantCulture)).Append('?');
                }
            }
        }

        private void CopyAll()
        {
            if (_batch == null || _busy) return;
            try
            {
                string text = PoemFormatter.FormatPlainText(_batch);
                Clipboard.SetDataObject(text, true, 5, 70);
                _statsStrip.ShowNotice(string.Format(CultureInfo.InvariantCulture, "已复制 {0} 首", _batch.Poems.Count));
            }
            catch (ExternalException)
            {
                _statsStrip.ShowNotice("剪贴板正忙，请稍后再点一次复制");
            }
            catch (Exception exception)
            {
                ShowFileError("复制没有成功", exception);
            }
        }

        private void OpenLexiconDialog()
        {
            if (_busy) return;
            bool changed = false;
            using (LexiconDialog dialog = new LexiconDialog(_customWords, _lexiconPath))
            {
                dialog.Icon = Icon;
                DialogResult result = dialog.ShowDialog(this);
                if (result == DialogResult.OK)
                {
                    changed = dialog.Changed;
                    _customWords = new List<CustomWord>(dialog.Words);
                    _generator.ReplaceCustomWords(_customWords);
                    _recipe.SetLexiconState(_generator.CustomWordCount, _generator.TotalWordCount - _generator.CustomWordCount);
                    if (changed)
                    {
                        _statsStrip.ShowNotice(string.Format(CultureInfo.InvariantCulture,
                            "词库已更新 · 自选 {0} 词 · 下一炉生效", _generator.CustomWordCount));
                    }
                }
            }

            _recipe.FocusGenerateButton();
        }

        private void OpenImageExportDialog()
        {
            if (_batch == null || _busy) return;
            bool changed;
            string outputDirectory = EnsureOutputDirectory(out changed);
            using (ImageExportDialog dialog = new ImageExportDialog(_batch, outputDirectory))
            {
                dialog.Icon = Icon;
                dialog.ShowDialog(this);
                if (!string.IsNullOrEmpty(dialog.ResultNotice)) _statsStrip.ShowNotice(dialog.ResultNotice);
                else if (changed) _statsStrip.ShowNotice("原输出位置不可用 · 本次使用可写位置");
            }

            _recipe.FocusGenerateButton();
        }

        private void UpdateOutputTooltip()
        {
            if (_masthead == null || _masthead.SettingsButton == null || _toolTip == null) return;
            _toolTip.SetToolTip(_masthead.SettingsButton, "设置 · 当前默认输出位置："
                + (string.IsNullOrEmpty(_outputDirectory) ? "未设置" : _outputDirectory));
        }

        private string EnsureOutputDirectory(out bool changed)
        {
            changed = false;
            if (!string.IsNullOrEmpty(_outputDirectory) && ExportDirectoryService.IsWritableDirectory(_outputDirectory))
            {
                return _outputDirectory;
            }

            bool fallback;
            bool lowIntegrity;
            string replacement = ExportDirectoryService.ResolveStartupOutput(
                string.Empty, Application.StartupPath, out fallback, out lowIntegrity);
            if (!string.Equals(replacement, _outputDirectory, StringComparison.OrdinalIgnoreCase)) changed = true;
            _outputDirectory = replacement;
            UpdateOutputTooltip();
            return _outputDirectory;
        }

        private void OpenSettingsDialog()
        {
            if (_busy) return;
            using (SettingsDialog dialog = new SettingsDialog(_outputDirectory))
            {
                dialog.Icon = Icon;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _outputDirectory = dialog.OutputDirectory;
                    _settings.OutputDirectory = _outputDirectory;
                    UpdateOutputTooltip();

                    bool saved = true;
                    string saveError = null;
                    try { _settings.Save(_settingsPath); }
                    catch (Exception exception)
                    {
                        saved = false;
                        saveError = exception.Message;
                    }

                    if (saved)
                    {
                        _statsStrip.ShowNotice("设置已保存 · 输出位置已更新");
                    }
                    else
                    {
                        _statsStrip.ShowNotice("输出位置已更新 · 设置文件未能写入");
                        MessageBox.Show(this,
                            "输出位置已在本次运行中生效，但设置文件没有写入：\r\n\r\n" + saveError
                            + "\r\n\r\n下次打开时可能恢复为原输出位置。\r\n" + _settingsPath,
                            "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }

            _recipe.FocusGenerateButton();
        }

        private void SaveToFile()
        {
            if (_batch == null || _busy) return;
            bool changed;
            string outputDirectory = EnsureOutputDirectory(out changed);
            if (changed) _statsStrip.ShowNotice("原输出位置不可用 · 本次使用可写位置");
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "保存诗稿";
                dialog.Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*";
                dialog.FilterIndex = 1;
                dialog.DefaultExt = "txt";
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.CheckPathExists = true;
                dialog.ValidateNames = true;
                dialog.RestoreDirectory = true;
                dialog.FileName = "浮辞诗稿_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".txt";
                if (!string.IsNullOrEmpty(outputDirectory) && Directory.Exists(outputDirectory))
                {
                    dialog.InitialDirectory = outputDirectory;
                }

                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    string path = dialog.FileName;
                    File.WriteAllText(path, PoemFormatter.FormatPlainText(_batch), new UTF8Encoding(true));
                    _statsStrip.ShowNotice("已保存 · " + Path.GetFileName(path));
                }
                catch (Exception exception)
                {
                    ShowFileError("诗稿没有保存成功", exception);
                }
            }
        }

        private void ShowFileError(string title, Exception exception)
        {
            MessageBox.Show(this,
                title + "。\r\n\r\n" + exception.Message + "\r\n\r\n诗稿还在窗口中，可以在「设置」里选择一个可写输出文件夹，或换个位置再保存；也可以选中文字手动复制。",
                "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter && e.Control)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (!_busy)
                {
                    Task ignored = GenerateAsync();
                }
            }
            else if (e.KeyCode == Keys.C && e.Control && e.Shift)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (!_busy) CopyAll();
            }
            else if (e.KeyCode == Keys.S && e.Control)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (!_busy) SaveToFile();
            }
            else if (e.KeyCode == Keys.P && e.Control && e.Shift)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OpenImageExportDialog();
            }
        }
    }
}
