using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using FuCi.Core;

namespace FuCi.Desktop.Posters
{
    internal sealed class PosterTextRow
    {
        public string Text { get; set; }
        public float GapBefore { get; set; }
    }

    internal sealed class PosterPage
    {
        public int Index { get; set; }
        public List<PosterTextRow> Rows { get; private set; }

        public PosterPage()
        {
            Rows = new List<PosterTextRow>();
        }
    }

    internal sealed class PosterDocument
    {
        public Poem Poem { get; set; }
        public IPosterTheme Theme { get; set; }
        public string Title { get; set; }
        public string[] TitleLines { get; set; }
        public float TitleFontSize { get; set; }
        public float TitleLineHeight { get; set; }
        public float BodyFontSize { get; set; }
        public float BodyLineHeight { get; set; }
        public float StanzaGap { get; set; }
        public List<PosterPage> Pages { get; private set; }

        public PosterDocument()
        {
            Pages = new List<PosterPage>();
        }

        public int PageCount
        {
            get { return Pages.Count; }
        }
    }

    internal sealed class PosterLayoutSpec
    {
        public RectangleF TitleArea { get; set; }
        public RectangleF BodyArea { get; set; }
        public string TitleFamily { get; set; }
        public string BodyFamily { get; set; }
        public FontStyle TitleStyle { get; set; }
        public FontStyle BodyStyle { get; set; }
        public float TitleFontMax { get; set; }
        public float TitleFontMin { get; set; }
        public float BodyFontMax { get; set; }
        public float BodyFontMin { get; set; }
        public float TitleLineHeightFactor { get; set; }
        public float BodyLineHeightFactor { get; set; }
        public float StanzaGapFactor { get; set; }
        public int TitleMaxLines { get; set; }
        public int PreferredRowsPerPage { get; set; }
        public bool CenterTitle { get; set; }

        public PosterLayoutSpec()
        {
            TitleStyle = FontStyle.Bold;
            BodyStyle = FontStyle.Regular;
            TitleLineHeightFactor = 1.18f;
            BodyLineHeightFactor = 1.72f;
            StanzaGapFactor = 0.55f;
            TitleMaxLines = 2;
            PreferredRowsPerPage = 14;
        }
    }

    internal interface IPosterTheme
    {
        string Id { get; }
        string Name { get; }
        string Tagline { get; }
        Color Swatch { get; }
        Color SwatchSecondary { get; }
        PosterLayoutSpec Layout { get; }
        void Render(Graphics graphics, PosterDocument document, int pageIndex);
    }

    internal static class PosterFonts
    {
        private static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>();

        public static Font Get(string family, float pixelSize, FontStyle style)
        {
            string key = family + "|" + pixelSize.ToString("0.##", CultureInfo.InvariantCulture) + "|" + ((int)style);
            Font font;
            if (!Cache.TryGetValue(key, out font))
            {
                font = new Font(family, pixelSize, style, GraphicsUnit.Pixel);
                Cache[key] = font;
            }

            return font;
        }
    }

    internal static class PosterText
    {
        private static readonly StringFormat Typographic = CreateTypographic();
        private static readonly StringFormat Centered = CreateCentered();
        private static readonly StringFormat RightAligned = CreateRightAligned();
        private static readonly StringFormat LeftNoWrap = CreateLeftNoWrap();

        private static StringFormat CreateTypographic()
        {
            StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            format.Trimming = StringTrimming.None;
            return format;
        }

        private static StringFormat CreateCentered()
        {
            StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.Alignment = StringAlignment.Center;
            format.LineAlignment = StringAlignment.Center;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.Trimming = StringTrimming.None;
            return format;
        }

        private static StringFormat CreateRightAligned()
        {
            StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.Alignment = StringAlignment.Far;
            format.LineAlignment = StringAlignment.Center;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.Trimming = StringTrimming.None;
            return format;
        }

        private static StringFormat CreateLeftNoWrap()
        {
            StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.Alignment = StringAlignment.Near;
            format.LineAlignment = StringAlignment.Center;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.Trimming = StringTrimming.None;
            return format;
        }

        public static float MeasureWidth(Graphics graphics, string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            return graphics.MeasureString(text, font, 100000, Typographic).Width;
        }

        public static string[] Wrap(Graphics graphics, string text, Font font, float maxWidth)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                lines.Add(string.Empty);
                return lines.ToArray();
            }

            StringBuilder current = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n')
                {
                    lines.Add(current.ToString());
                    current.Length = 0;
                    continue;
                }

                current.Append(c);
                if (current.Length <= 1) continue;
                if (MeasureWidth(graphics, current.ToString(), font) <= maxWidth + 0.05f) continue;

                current.Length--;
                if (IsClosingPunctuation(c))
                {
                    // 标点不另起一行：允许行尾多挂一个字宽。
                    current.Append(c);
                    lines.Add(current.ToString());
                    current.Length = 0;
                    continue;
                }

                if (current.Length > 0 && IsOpeningPunctuation(current[current.Length - 1]))
                {
                    char opening = current[current.Length - 1];
                    current.Length--;
                    if (current.Length > 0) lines.Add(current.ToString());
                    current.Length = 0;
                    current.Append(opening).Append(c);
                    continue;
                }

                if (current.Length > 0) lines.Add(current.ToString());
                current.Length = 0;
                current.Append(c);
            }

            if (current.Length > 0 || lines.Count == 0) lines.Add(current.ToString());
            RebalanceTail(graphics, lines, font, maxWidth);
            return lines.ToArray();
        }

        private static void RebalanceTail(Graphics graphics, List<string> lines, Font font, float maxWidth)
        {
            // 不让末行只剩一两个孤零零的字（尤其是标题的“了”“剃刀”）。
            // 从上一行末尾借字过来，保持字序不变，并确保仍在栏宽内。
            int index = lines.Count - 1;
            for (int guard = 0; guard < 10 && index > 0; guard++)
            {
                string tail = lines[index];
                string previous = lines[index - 1];
                if (VisibleLength(tail) >= 3 || VisibleLength(previous) <= 4) break;
                char moved = previous[previous.Length - 1];
                if (IsClosingPunctuation(moved) || IsOpeningPunctuation(moved)) break;
                string candidateTail = moved + tail;
                if (MeasureWidth(graphics, candidateTail, font) > maxWidth + 0.05f) break;
                lines[index] = candidateTail;
                lines[index - 1] = previous.Substring(0, previous.Length - 1);
            }
        }

        private static int VisibleLength(string text)
        {
            int count = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (IsClosingPunctuation(c) || IsOpeningPunctuation(c)) continue;
                if (char.IsWhiteSpace(c)) continue;
                count++;
            }

            return count;
        }

        private static bool IsClosingPunctuation(char c)
        {
            return "，。？！；：、）》】」』”’…—·".IndexOf(c) >= 0;
        }

        private static bool IsOpeningPunctuation(char c)
        {
            return "（《【「『“‘".IndexOf(c) >= 0;
        }

        public static void DrawLeft(Graphics graphics, string text, Font font, Color color, float x, float y)
        {
            using (SolidBrush brush = new SolidBrush(color))
            {
                graphics.DrawString(text, font, brush, new PointF(x, y), Typographic);
            }
        }

        public static void DrawInRect(Graphics graphics, string text, Font font, Color color, RectangleF rect,
            StringAlignment alignment)
        {
            StringFormat format;
            if (alignment == StringAlignment.Center) format = Centered;
            else if (alignment == StringAlignment.Far) format = RightAligned;
            else format = LeftNoWrap;
            using (SolidBrush brush = new SolidBrush(color))
            {
                graphics.DrawString(text, font, brush, rect, format);
            }
        }

        public static void DrawCentered(Graphics graphics, string text, Font font, Color color, RectangleF rect)
        {
            DrawInRect(graphics, text, font, color, rect, StringAlignment.Center);
        }

        /// <summary>
        /// 以点定位的文字绘制：y 是文字行的垂直中心，x 由 alignment 决定是左端、中心还是右端。
        /// 对紧的行高也安全，不会像“矩形内垂直居中”那样在标题字号大于行高时把整行裁掉。
        /// </summary>
        public static void DrawPoint(Graphics graphics, string text, Font font, Color color, float x, float y,
            StringAlignment alignment)
        {
            StringFormat format;
            if (alignment == StringAlignment.Center) format = Centered;
            else if (alignment == StringAlignment.Far) format = RightAligned;
            else format = LeftNoWrap;
            using (SolidBrush brush = new SolidBrush(color))
            {
                graphics.DrawString(text, font, brush, new PointF(x, y), format);
            }
        }

        public static void DrawRight(Graphics graphics, string text, Font font, Color color, RectangleF rect)
        {
            DrawInRect(graphics, text, font, color, rect, StringAlignment.Far);
        }

        public static float CapHeightFor(Font font)
        {
            return font.GetHeight() * 0.78f;
        }
    }

    internal static class PosterRenderer
    {
        public const int Width = 1080;
        public const int Height = 1440;

        public static IPosterTheme[] CreateThemes()
        {
            return new IPosterTheme[]
            {
                new XuanPaperTheme(),
                new NightVoyageTheme(),
                new ButterLetterTheme(),
                new MidnightPopTheme()
            };
        }

        public static PosterDocument Build(Poem poem, IPosterTheme theme)
        {
            if (poem == null) throw new ArgumentNullException("poem");
            if (theme == null) throw new ArgumentNullException("theme");
            PosterLayoutSpec spec = theme.Layout;

            using (Bitmap measuringBitmap = new Bitmap(8, 8, PixelFormat.Format32bppPArgb))
            using (Graphics graphics = Graphics.FromImage(measuringBitmap))
            {
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                string[] titleLines = null;
                float titleFontSize = spec.TitleFontMin;
                for (float size = spec.TitleFontMax; size >= spec.TitleFontMin - 0.01f; size -= 2f)
                {
                    Font titleFont = PosterFonts.Get(spec.TitleFamily, size, spec.TitleStyle);
                    string[] lines = PosterText.Wrap(graphics, poem.Title, titleFont, spec.TitleArea.Width);
                    float textBlockHeight = lines.Length * size * spec.TitleLineHeightFactor;
                    if (lines.Length <= spec.TitleMaxLines && textBlockHeight <= spec.TitleArea.Height + 0.5f)
                    {
                        titleLines = lines;
                        titleFontSize = size;
                        break;
                    }
                }

                // 极长标题的兜底：继续缩小，保证所有字都留在卡片内。
                if (titleLines == null)
                {
                    for (float size = spec.TitleFontMin - 2f; size >= 24f; size -= 2f)
                    {
                        Font titleFont = PosterFonts.Get(spec.TitleFamily, size, spec.TitleStyle);
                        string[] lines = PosterText.Wrap(graphics, poem.Title, titleFont, spec.TitleArea.Width);
                        float textBlockHeight = lines.Length * size * spec.TitleLineHeightFactor;
                        if (lines.Length <= Math.Max(spec.TitleMaxLines, 2) && textBlockHeight <= spec.TitleArea.Height + 0.5f
                            || size <= 24f)
                        {
                            titleLines = lines;
                            titleFontSize = size;
                            break;
                        }
                    }
                }

                if (titleLines == null)
                {
                    titleLines = new string[] { poem.Title };
                    titleFontSize = 24f;
                }

                int targetPages = Math.Max(1, (int)Math.Ceiling(poem.LineCount / (double)spec.PreferredRowsPerPage));
                float bodyFontSize = spec.BodyFontMin;
                List<PosterPage> chosenPages = null;
                for (float size = spec.BodyFontMax; size >= spec.BodyFontMin - 0.01f; size -= 2f)
                {
                    List<PosterPage> pages = Paginate(graphics, poem, spec, size);
                    chosenPages = pages;
                    bodyFontSize = size;
                    if (pages.Count <= targetPages) break;
                }

                if (chosenPages == null) chosenPages = Paginate(graphics, poem, spec, spec.BodyFontMin);

                PosterDocument document = new PosterDocument();
                document.Poem = poem;
                document.Theme = theme;
                document.Title = poem.Title;
                document.TitleLines = titleLines;
                document.TitleFontSize = titleFontSize;
                document.TitleLineHeight = titleFontSize * spec.TitleLineHeightFactor;
                document.BodyFontSize = bodyFontSize;
                document.BodyLineHeight = bodyFontSize * spec.BodyLineHeightFactor;
                document.StanzaGap = bodyFontSize * spec.StanzaGapFactor;
                for (int i = 0; i < chosenPages.Count; i++)
                {
                    chosenPages[i].Index = i;
                    document.Pages.Add(chosenPages[i]);
                }

                return document;
            }
        }

        private static List<PosterPage> Paginate(Graphics graphics, Poem poem, PosterLayoutSpec spec, float bodyFontSize)
        {
            Font bodyFont = PosterFonts.Get(spec.BodyFamily, bodyFontSize, spec.BodyStyle);
            float lineHeight = bodyFontSize * spec.BodyLineHeightFactor;
            float stanzaGap = bodyFontSize * spec.StanzaGapFactor;
            List<PosterPage> pages = new List<PosterPage>();
            PosterPage current = new PosterPage();
            float used = 0f;

            for (int i = 0; i < poem.Lines.Count; i++)
            {
                string[] wrapped = PosterText.Wrap(graphics, poem.Lines[i].Text, bodyFont, spec.BodyArea.Width);
                float gapBefore = current.Rows.Count == 0 ? 0f : (i > 0 && poem.Lines[i - 1].EndsStanza ? stanzaGap : 0f);
                float blockHeight = wrapped.Length * lineHeight;
                if (current.Rows.Count > 0 && used + gapBefore + blockHeight > spec.BodyArea.Height + 0.5f)
                {
                    pages.Add(current);
                    current = new PosterPage();
                    used = 0f;
                    gapBefore = 0f;
                }

                for (int r = 0; r < wrapped.Length; r++)
                {
                    PosterTextRow row = new PosterTextRow();
                    row.Text = wrapped[r];
                    row.GapBefore = r == 0 ? gapBefore : 0f;
                    current.Rows.Add(row);
                }

                used += gapBefore + blockHeight;
            }

            pages.Add(current);
            return pages;
        }

        public static Bitmap Render(PosterDocument document, int pageIndex)
        {
            if (document == null) throw new ArgumentNullException("document");
            if (pageIndex < 0 || pageIndex >= document.PageCount) throw new ArgumentOutOfRangeException("pageIndex");
            Bitmap bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            bitmap.SetResolution(96f, 96f);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.Clear(Color.White);
                document.Theme.Render(graphics, document, pageIndex);
            }

            return bitmap;
        }

        /// <summary>按给定宽高渲染缩略图（先把 1080×1440 母版缩好，保证缩略图清晰）。</summary>
        public static Bitmap RenderThumbnail(PosterDocument document, int pageIndex, int width, int height)
        {
            using (Bitmap full = Render(document, pageIndex))
            {
                Bitmap thumbnail = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                thumbnail.SetResolution(96f, 96f);
                using (Graphics graphics = Graphics.FromImage(thumbnail))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (ImageAttributes attributes = new ImageAttributes())
                    {
                        attributes.SetWrapMode(WrapMode.TileFlipXY);
                        graphics.DrawImage(full, new Rectangle(0, 0, width, height), 0, 0, full.Width, full.Height, GraphicsUnit.Pixel, attributes);
                    }
                }

                return thumbnail;
            }
        }

        public static void SavePng(Bitmap bitmap, string path)
        {
            if (bitmap == null) throw new ArgumentNullException("bitmap");
            bitmap.Save(path, ImageFormat.Png);
        }
    }
}
