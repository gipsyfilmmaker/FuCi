using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using FuCi.Core;
using FuCi.Desktop;
using FuCi.Desktop.Posters;

namespace FuCi.PosterTests
{
    /// <summary>海报排版/分页/渲染的自动检查，不依赖界面。build.ps1 的默认完整构建会运行它。</summary>
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> Failures = new List<string>();

        private static int Main()
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            UiScale.Factor = 1f;
            try
            {
                TestCatalog();
                TestCases();
            }
            catch (Exception exception)
            {
                Check(false, "poster tests threw: " + exception);
            }

            Console.WriteLine("==== Poster tests: " + _passed + " passed, " + _failed + " failed ====");
            for (int i = 0; i < Failures.Count; i++) Console.WriteLine("  - " + Failures[i]);
            return _failed == 0 ? 0 : 1;
        }

        private static void Check(bool condition, string message)
        {
            if (condition) { _passed++; return; }
            _failed++;
            Failures.Add(message);
            Console.WriteLine("  FAIL: " + message);
        }

        private static void TestCatalog()
        {
            IPosterTheme[] themes = PosterRenderer.CreateThemes();
            Check(themes.Length == 4, "应有 4 款海报样式。");
            HashSet<string> ids = new HashSet<string>();
            HashSet<string> names = new HashSet<string>();
            for (int i = 0; i < themes.Length; i++)
            {
                Check(ids.Add(themes[i].Id), "样式 Id 不应重复：" + themes[i].Id);
                Check(names.Add(themes[i].Name), "样式名不应重复：" + themes[i].Name);
                Check(themes[i].Tagline.Length > 3, "样式应有说明：" + themes[i].Id);
                PosterLayoutSpec spec = themes[i].Layout;
                Check(spec.TitleArea.Width > 300 && spec.TitleArea.Height > 80, "标题区应足够大：" + themes[i].Id);
                Check(spec.BodyArea.Width > 300 && spec.BodyArea.Height > 300, "正文区应足够大：" + themes[i].Id);
                Check(PosterRenderer.Width == 1080 && PosterRenderer.Height == 1440, "海报规格应为 1080×1440 竖版：" + themes[i].Id);
                Check(spec.TitleFontMin >= 24 && spec.BodyFontMin >= 20, "字号下限应保证可读：" + themes[i].Id);
                Check(spec.PreferredRowsPerPage >= 8, "每页舒适行数应合理：" + themes[i].Id);
                Console.WriteLine("  theme " + themes[i].Id + ": " + themes[i].Name + " | " + themes[i].Tagline);
            }
        }

        private static void TestCases()
        {
            IPosterTheme[] themes = PosterRenderer.CreateThemes();
            MosaicPoemGenerator generator = new MosaicPoemGenerator();
            int[][] cases = new int[][]
            {
                new int[] { 1, 10, 96, 20261220 },
                new int[] { 6, 10, 96, 314159 },
                new int[] { 5, 4, 360, 77 },
                new int[] { 4, 24, 360, 88 },
                new int[] { 3, 24, 24, 5 },
                new int[] { 7, 13, 24, 7 },
                new int[] { 3, 21, 40, 11 }
            };

            int renderedPosters = 0;
            for (int c = 0; c < cases.Length; c++)
            {
                int count = cases[c][0];
                int line = cases[c][1];
                int poemLen = cases[c][2];
                int seed = cases[c][3];
                GenerationRequest request = new GenerationRequest();
                request.Count = count;
                request.AverageLineLength = line;
                request.AveragePoemLength = poemLen;
                request.Seed = seed;
                PoemBatch batch = generator.GenerateAsync(request, CancellationToken.None).GetAwaiter().GetResult();
                for (int p = 0; p < batch.Poems.Count; p++)
                {
                    Poem poem = batch.Poems[p];
                    string source = ConcatLines(poem);
                    for (int t = 0; t < themes.Length; t++)
                    {
                        IPosterTheme theme = themes[t];
                        PosterDocument doc = PosterRenderer.Build(poem, theme);
                        string tag = "[count=" + count + " line=" + line + " poem=" + poemLen + " seed=" + seed
                            + " poem#" + (p + 1) + " theme=" + theme.Id + "] ";
                        Check(doc.PageCount >= 1, tag + "至少应有一页。");
                        Check(doc.TitleLines.Length >= 1 && string.Concat(doc.TitleLines) == poem.Title,
                            tag + "标题不应在换行时丢失或增加字：" + poem.Title + " -> " + string.Join("/", doc.TitleLines));
                        Check(doc.TitleFontSize <= theme.Layout.TitleFontMax + 0.01f && doc.TitleFontSize >= 24f,
                            tag + "标题字号超出范围：" + doc.TitleFontSize);
                        Check(doc.BodyFontSize <= theme.Layout.BodyFontMax + 0.01f && doc.BodyFontSize >= theme.Layout.BodyFontMin - 0.01f,
                            tag + "正文字号超出范围：" + doc.BodyFontSize);
                        float titleHeight = doc.TitleLines.Length * doc.TitleLineHeight;
                        Check(titleHeight <= theme.Layout.TitleArea.Height + 0.5f || doc.TitleFontSize <= 24.01f,
                            tag + "标题应放进标题区：" + titleHeight + " > " + theme.Layout.TitleArea.Height);

                        StringBuilder allBody = new StringBuilder();
                        for (int pageIndex = 0; pageIndex < doc.PageCount; pageIndex++)
                        {
                            PosterPage page = doc.Pages[pageIndex];
                            Check(page.Rows.Count > 0, tag + "第 " + (pageIndex + 1) + " 页不应为空页。");
                            float used = 0f;
                            for (int r = 0; r < page.Rows.Count; r++)
                            {
                                PosterTextRow row = page.Rows[r];
                                Check(row.Text.Length > 0, tag + "存在空行。");
                                if (r == 0) Check(row.GapBefore == 0f, tag + "每页第一行不应带段前空隙。");
                                used += row.GapBefore + doc.BodyLineHeight;
                                allBody.Append(row.Text);
                            }

                            Check(used <= theme.Layout.BodyArea.Height + 0.6f,
                                tag + "正文超出正文区高度：" + used + " > " + theme.Layout.BodyArea.Height);
                        }

                        Check(allBody.ToString() == source, tag + "分页/换行后正文应与原诗逐字一致（不丢字、不加字）。");
                        if (doc.PageCount > 1) Check(doc.Pages[0].Rows.Count > 0, tag + "多页诗卡首图不应为空。");

                        using (Bitmap bitmap = PosterRenderer.Render(doc, 0))
                        {
                            Check(bitmap.Width == 1080 && bitmap.Height == 1440, tag + "成品尺寸应为 1080×1440。");
                            using (MemoryStream png = new MemoryStream())
                            {
                                bitmap.Save(png, ImageFormat.Png);
                                byte[] data = png.ToArray();
                                Check(data.Length > 5000, tag + "PNG 数据过小，可能是一片空白。");
                                Check(data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47,
                                    tag + "保存结果应为有效 PNG 签名。");
                            }

                            renderedPosters++;
                        }

                        using (Bitmap thumb = PosterRenderer.RenderThumbnail(doc, 0, 300, 400))
                        {
                            Check(thumb.Width == 300 && thumb.Height == 400, tag + "缩略图尺寸错误。");
                        }
                    }
                }
            }

            Console.WriteLine("  rendered full-size posters: " + renderedPosters);
            Check(renderedPosters >= 80, "应覆盖足够多的样式/篇幅组合，实际 " + renderedPosters);
        }

        private static string ConcatLines(Poem poem)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < poem.Lines.Count; i++) builder.Append(poem.Lines[i].Text);
            return builder.ToString();
        }
    }

}
