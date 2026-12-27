using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using FuCi.Desktop.Controls;
using FuCi.Desktop.Posters;

namespace FuCi.Desktop
{
    /// <summary>设置：至少包括默认输出文件夹。只写本机偏好，不联网、不保存诗稿或上传内容。</summary>
    internal sealed class SettingsDialog : Form
    {
        private CardPanel _card;
        private Label _titleLabel;
        private Label _descriptionLabel;
        private TextBox _pathBox;
        private PillButton _browseButton;
        private PillButton _defaultButton;
        private PillButton _openButton;
        private Label _statusLabel;
        private Label _footerHintLabel;
        private PillButton _cancelButton;
        private PillButton _saveButton;

        private string _outputDirectory;

        public SettingsDialog(string currentOutputDirectory)
        {
            _outputDirectory = string.Empty;
            ConfigureWindow();
            BuildControls();
            _pathBox.Text = currentOutputDirectory ?? string.Empty;
            SetNeutralStatus();
            SizeForScreen();
        }

        public string OutputDirectory
        {
            get { return _outputDirectory; }
        }

        private static int S(float value) { return UiScale.S(value); }

        private void ConfigureWindow()
        {
            Text = "设置 · 浮辞";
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
            ClientSize = new Size(S(690), S(382));
        }

        private void SizeForScreen()
        {
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int chromeWidth = Width - ClientSize.Width;
            int chromeHeight = Height - ClientSize.Height;
            int targetWidth = Math.Min(S(690), workArea.Width - S(18));
            int targetHeight = Math.Min(S(382), workArea.Height - chromeHeight - S(8));
            ClientSize = new Size(Math.Max(S(610), targetWidth), Math.Max(S(340), targetHeight));
            MinimumSize = new Size(Width, Height);
        }

        private static PillButton MakeButton(string text, string accessibleName, bool accent)
        {
            PillButton button = new PillButton();
            button.Text = text;
            button.Font = UiFonts.Ui(9f, FontStyle.Bold);
            button.CornerRadius = 8f;
            button.BorderWidth = 1f;
            button.AccessibleName = accessibleName;
            if (accent)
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
            else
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

            return button;
        }

        private void BuildControls()
        {
            _card = new CardPanel();
            _card.FillColor = Palette.Paper;
            _card.BorderColor = Palette.Border;

            _titleLabel = new Label();
            _titleLabel.Text = "输出位置";
            _titleLabel.AutoSize = false;
            _titleLabel.BackColor = Palette.Paper;
            _titleLabel.ForeColor = Palette.Ink;
            _titleLabel.Font = UiFonts.Title(15f, FontStyle.Bold);
            _titleLabel.TextAlign = ContentAlignment.MiddleLeft;

            _descriptionLabel = new Label();
            _descriptionLabel.Text = "保存 TXT 与诗卡时，保存窗口会默认打开这个文件夹；每次仍可临时改到别处。";
            _descriptionLabel.AutoSize = false;
            _descriptionLabel.BackColor = Palette.Paper;
            _descriptionLabel.ForeColor = Palette.InkSoft;
            _descriptionLabel.Font = UiFonts.Ui(8.6f, FontStyle.Regular);
            _descriptionLabel.TextAlign = ContentAlignment.MiddleLeft;
            _descriptionLabel.AutoEllipsis = true;

            _pathBox = new TextBox();
            _pathBox.BorderStyle = BorderStyle.FixedSingle;
            _pathBox.BackColor = Palette.PaperSoft;
            _pathBox.ForeColor = Palette.Ink;
            _pathBox.Font = UiFonts.Ui(9.5f, FontStyle.Regular);
            _pathBox.AutoSize = false;
            _pathBox.AccessibleName = "默认输出文件夹";
            _pathBox.AccessibleDescription = "浮辞保存 TXT 和诗卡时默认打开的文件夹。可以直接粘贴或输入路径。";
            _pathBox.TextChanged += delegate { SetNeutralStatus(); };

            _browseButton = MakeButton("选择文件夹…", "浏览并选择输出文件夹", false);
            _browseButton.Click += delegate { BrowseForFolder(); };

            _defaultButton = MakeButton("恢复默认位置", "把输出位置恢复为推荐的可写文件夹", false);
            _defaultButton.Font = UiFonts.Ui(8.6f, FontStyle.Bold);
            _defaultButton.Click += delegate { RestoreDefaultFolder(); };

            _openButton = MakeButton("打开文件夹", "在资源管理器中打开当前输出文件夹", false);
            _openButton.Font = UiFonts.Ui(8.6f, FontStyle.Bold);
            _openButton.Click += delegate { OpenCurrentFolder(); };

            _statusLabel = new Label();
            _statusLabel.AutoSize = false;
            _statusLabel.BackColor = Palette.Paper;
            _statusLabel.ForeColor = Palette.InkSoft;
            _statusLabel.Font = UiFonts.Ui(8.7f, FontStyle.Regular);
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.AccessibleName = "输出位置状态";

            _footerHintLabel = new Label();
            _footerHintLabel.AutoSize = false;
            _footerHintLabel.BackColor = Palette.Canvas;
            _footerHintLabel.ForeColor = Palette.InkSoft;
            _footerHintLabel.Font = UiFonts.Ui(8.7f, FontStyle.Regular);
            _footerHintLabel.TextAlign = ContentAlignment.MiddleLeft;
            _footerHintLabel.AutoEllipsis = true;
            _footerHintLabel.Text = "设置只保存在本机，不会联网或上传任何内容。";

            _cancelButton = MakeButton("取消", "取消设置", false);
            _cancelButton.BackColor = Palette.Canvas;
            _cancelButton.Font = UiFonts.Ui(9.5f, FontStyle.Bold);
            _cancelButton.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            _saveButton = MakeButton("保存设置", "验证并保存设置", true);
            _saveButton.BackColor = Palette.Canvas;
            _saveButton.Font = UiFonts.Ui(9.8f, FontStyle.Bold);
            _saveButton.Click += delegate { SaveSettings(); };

            _card.Controls.Add(_titleLabel);
            _card.Controls.Add(_descriptionLabel);
            _card.Controls.Add(_pathBox);
            _card.Controls.Add(_browseButton);
            _card.Controls.Add(_defaultButton);
            _card.Controls.Add(_openButton);
            _card.Controls.Add(_statusLabel);

            Controls.Add(_card);
            Controls.Add(_footerHintLabel);
            Controls.Add(_cancelButton);
            Controls.Add(_saveButton);

            _pathBox.TabIndex = 0;
            _browseButton.TabIndex = 1;
            _defaultButton.TabIndex = 2;
            _openButton.TabIndex = 3;
            _cancelButton.TabIndex = 4;
            _saveButton.TabIndex = 5;
        }

        private void SetNeutralStatus()
        {
            _statusLabel.ForeColor = Palette.InkSoft;
            _statusLabel.Text = "按“保存设置”时检查这个文件夹是否可写。";
        }

        private void SetStatus(string message, bool error)
        {
            _statusLabel.ForeColor = error ? Palette.AccentDark : Palette.MossDark;
            _statusLabel.Text = message ?? string.Empty;
        }

        private void BrowseForFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择浮辞的默认输出文件夹";
                dialog.ShowNewFolderButton = true;
                string existing = _pathBox.Text.Trim();
                if (existing.Length > 0 && Directory.Exists(existing)) dialog.SelectedPath = existing;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _pathBox.Text = dialog.SelectedPath;
                }
            }
        }

        private void RestoreDefaultFolder()
        {
            string fallback = ExportDirectoryService.FindWritableDefault(Application.StartupPath);
            if (string.IsNullOrEmpty(fallback))
            {
                SetStatus("没有找到可写的默认文件夹，请手动选择。", true);
                return;
            }

            _pathBox.Text = fallback;
            SetStatus("已填入当前推荐的默认位置；按“保存设置”生效。", false);
        }

        private void OpenCurrentFolder()
        {
            string normalized;
            string error;
            if (!ExportDirectoryService.TryPrepareDirectory(_pathBox.Text, out normalized, out error))
            {
                SetStatus("无法打开：" + error, true);
                return;
            }

            try
            {
                _pathBox.Text = normalized;
                Process.Start("explorer.exe", "\"" + normalized + "\"");
            }
            catch (Exception exception)
            {
                SetStatus("无法打开资源管理器：" + exception.Message, true);
            }
        }

        private void SaveSettings()
        {
            string normalized;
            string error;
            if (!ExportDirectoryService.TryPrepareDirectory(_pathBox.Text, out normalized, out error))
            {
                SetStatus("这个位置不能保存：" + error, true);
                if (_pathBox.CanFocus) _pathBox.Focus();
                _pathBox.SelectAll();
                return;
            }

            _outputDirectory = normalized;
            _pathBox.Text = normalized;
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_pathBox.CanFocus) _pathBox.Focus();
            _pathBox.SelectAll();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            if (keyData == Keys.Enter && ActiveControl == _pathBox)
            {
                SaveSettings();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            ArrangeChildren();
        }

        private void ArrangeChildren()
        {
            if (_card == null || _saveButton == null) return;
            if (ClientSize.Width < 120 || ClientSize.Height < 120) return;
            int marginX = S(28);
            int footerHeight = S(42);
            int footerY = ClientSize.Height - S(16) - footerHeight;
            int saveWidth = S(112);
            int cancelWidth = S(84);
            _saveButton.SetBounds(ClientSize.Width - marginX - saveWidth, footerY + S(2), saveWidth, S(38));
            _cancelButton.SetBounds(_saveButton.Left - S(8) - cancelWidth, footerY + S(2), cancelWidth, S(38));
            _footerHintLabel.SetBounds(marginX, footerY, Math.Max(S(80), _cancelButton.Left - marginX - S(12)), footerHeight);

            int cardTop = S(94);
            int cardBottom = footerY - S(14);
            _card.SetBounds(marginX, cardTop, ClientSize.Width - marginX * 2, Math.Max(S(150), cardBottom - cardTop));

            int cw = _card.Width;
            int inset = S(20);
            int innerWidth = cw - inset * 2;
            _titleLabel.SetBounds(inset, S(13), innerWidth, S(28));
            _descriptionLabel.SetBounds(inset, S(43), innerWidth, S(20));

            int browseWidth = S(120);
            _pathBox.SetBounds(inset, S(76), innerWidth - browseWidth - S(8), S(32));
            _browseButton.SetBounds(cw - inset - browseWidth, S(75), browseWidth, S(34));
            _defaultButton.SetBounds(inset, S(122), S(112), S(30));
            _openButton.SetBounds(inset + S(112) + S(8), S(122), S(98), S(30));
            _statusLabel.SetBounds(inset, S(160), innerWidth, S(40));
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
            int marginX = S(28);
            PosterText.DrawInRect(graphics, "设 置   /   PREFERENCES", UiFonts.Ui(9f, FontStyle.Bold), Palette.Accent,
                new RectangleF(marginX, S(8), S(400), S(18)), StringAlignment.Near);
            PosterText.DrawPoint(graphics, "设置浮辞的落笔处", UiFonts.Title(21f, FontStyle.Bold), Palette.Ink,
                marginX, S(40f), StringAlignment.Near);
            PosterText.DrawInRect(graphics, "选定默认输出位置；TXT 与诗卡保存时都会从这里开始。",
                UiFonts.Ui(8.9f, FontStyle.Regular), Palette.InkSoft,
                new RectangleF(marginX, S(59), S(620), S(20)), StringAlignment.Near);
        }
    }
}
