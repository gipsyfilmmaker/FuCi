using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace FuCi.Desktop.Posters
{
    internal static class PosterShapes
    {
        public static GraphicsPath RoundRect(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 0.1f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            RectangleF arc = new RectangleF(bounds.X, bounds.Y, diameter, diameter);
            path.AddArc(arc, 180f, 90f);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270f, 90f);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0f, 90f);
            arc.X = bounds.X;
            path.AddArc(arc, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static PointF[] StarPoints(float cx, float cy, float outerRadius, float innerRadius, int points, float rotationDegrees)
        {
            PointF[] result = new PointF[points * 2];
            double start = (rotationDegrees - 90f) * Math.PI / 180.0;
            for (int i = 0; i < points * 2; i++)
            {
                double radius = i % 2 == 0 ? outerRadius : innerRadius;
                double angle = start + i * Math.PI / points;
                result[i] = new PointF(cx + (float)(Math.Cos(angle) * radius), cy + (float)(Math.Sin(angle) * radius));
            }

            return result;
        }
    }

    internal abstract class PosterThemeBase : IPosterTheme
    {
        public abstract string Id { get; }
        public abstract string Name { get; }
        public abstract string Tagline { get; }
        public abstract Color Swatch { get; }
        public abstract Color SwatchSecondary { get; }
        public abstract PosterLayoutSpec Layout { get; }
        public abstract void Render(Graphics graphics, PosterDocument document, int pageIndex);

        protected static Color Rgb(int r, int g, int b)
        {
            return Color.FromArgb(r, g, b);
        }

        protected static Color Alpha(Color color, int alpha)
        {
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        protected static Color Blend(Color first, Color second, float amount)
        {
            amount = Math.Max(0f, Math.Min(1f, amount));
            return Color.FromArgb(
                (int)Math.Round(first.R + (second.R - first.R) * amount),
                (int)Math.Round(first.G + (second.G - first.G) * amount),
                (int)Math.Round(first.B + (second.B - first.B) * amount));
        }

        protected static void FillGradientRectangle(Graphics graphics, RectangleF rect, Color from, Color to, float angle)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, from, to, angle))
            {
                brush.WrapMode = WrapMode.TileFlipXY;
                graphics.FillRectangle(brush, rect);
            }
        }

        protected static void FillGradientPath(Graphics graphics, GraphicsPath path, RectangleF bounds, Color from, Color to, float angle)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(bounds, from, to, angle))
            {
                brush.WrapMode = WrapMode.TileFlipXY;
                graphics.FillPath(brush, path);
            }
        }

        protected static void DrawSparkle(Graphics graphics, float cx, float cy, float radius, Color color, float thickness)
        {
            using (Pen pen = new Pen(color, thickness))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                graphics.DrawLine(pen, cx - radius, cy, cx + radius, cy);
                graphics.DrawLine(pen, cx, cy - radius, cx, cy + radius);
            }

            using (SolidBrush brush = new SolidBrush(color))
            {
                float dot = Math.Max(1.3f, radius * 0.17f);
                graphics.FillEllipse(brush, cx - dot, cy - dot, dot * 2f, dot * 2f);
            }
        }

        protected static void DrawGrain(Graphics graphics, int seed, int count, int maxAlpha, Color dark, Color light)
        {
            Random random = new Random(seed);
            using (SolidBrush darkLow = new SolidBrush(Alpha(dark, Math.Max(2, maxAlpha / 3))))
            using (SolidBrush darkHigh = new SolidBrush(Alpha(dark, maxAlpha)))
            using (SolidBrush lightLow = new SolidBrush(Alpha(light, Math.Max(2, maxAlpha / 3))))
            using (SolidBrush lightHigh = new SolidBrush(Alpha(light, maxAlpha)))
            {
                SolidBrush[] brushes = new SolidBrush[] { darkLow, darkHigh, lightLow, lightHigh };
                for (int i = 0; i < count; i++)
                {
                    float x = (float)random.NextDouble() * PosterRenderer.Width;
                    float y = (float)random.NextDouble() * PosterRenderer.Height;
                    float size = 0.7f + (float)random.NextDouble() * 1.9f;
                    SolidBrush brush = brushes[random.Next(brushes.Length)];
                    graphics.FillEllipse(brush, x, y, size, size);
                }
            }
        }

        protected void DrawTitleLines(Graphics graphics, PosterDocument document, Color color, float dx, float dy)
        {
            Font font = PosterFonts.Get(Layout.TitleFamily, document.TitleFontSize, Layout.TitleStyle);
            float centerY = Layout.TitleArea.Y + dy + document.TitleLineHeight / 2f;
            for (int i = 0; i < document.TitleLines.Length; i++)
            {
                if (Layout.CenterTitle)
                {
                    PosterText.DrawPoint(graphics, document.TitleLines[i], font, color,
                        Layout.TitleArea.X + dx + Layout.TitleArea.Width / 2f, centerY, StringAlignment.Center);
                }
                else
                {
                    PosterText.DrawPoint(graphics, document.TitleLines[i], font, color,
                        Layout.TitleArea.X + dx, centerY, StringAlignment.Near);
                }

                centerY += document.TitleLineHeight;
            }
        }

        protected float DrawBodyLines(Graphics graphics, PosterDocument document, int pageIndex, Color color, float dx, float dy)
        {
            Font font = PosterFonts.Get(Layout.BodyFamily, document.BodyFontSize, Layout.BodyStyle);
            float y = Layout.BodyArea.Y + dy;
            System.Collections.Generic.List<PosterTextRow> rows = document.Pages[pageIndex].Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                PosterTextRow row = rows[i];
                y += row.GapBefore;
                PosterText.DrawInRect(graphics, row.Text, font, color,
                    new RectangleF(Layout.BodyArea.X + dx, y, Layout.BodyArea.Width, document.BodyLineHeight), StringAlignment.Near);
                y += document.BodyLineHeight;
            }

            return y;
        }

        protected static string PageCounter(PosterDocument document, int pageIndex, bool plain)
        {
            if (document.PageCount <= 1 && plain) return "01";
            if (document.PageCount <= 1) return "NO. 01";
            return string.Format(CultureInfo.InvariantCulture, "{0:00} / {1:00}", pageIndex + 1, document.PageCount);
        }

        protected static void DrawFourPointStar(Graphics graphics, float cx, float cy, float radius, Color fill, Color outline, float outlineWidth)
        {
            PointF[] points = PosterShapes.StarPoints(cx, cy, radius, radius * 0.33f, 4, 0f);
            using (GraphicsPath path = new GraphicsPath())
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(outline, outlineWidth))
            {
                path.AddPolygon(points);
                pen.LineJoin = LineJoin.Round;
                graphics.FillPath(brush, path);
                if (outlineWidth > 0f) graphics.DrawPath(pen, path);
            }
        }

        protected static void DrawFivePointStar(Graphics graphics, float cx, float cy, float radius, float rotation, Color fill, Color outline, float outlineWidth)
        {
            PointF[] points = PosterShapes.StarPoints(cx, cy, radius, radius * 0.43f, 5, rotation);
            using (GraphicsPath path = new GraphicsPath())
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(outline, outlineWidth))
            {
                path.AddPolygon(points);
                pen.LineJoin = LineJoin.Round;
                graphics.FillPath(brush, path);
                if (outlineWidth > 0f) graphics.DrawPath(pen, path);
            }
        }

        protected static void DrawDotsPattern(Graphics graphics, float startX, float startY, int columns, int rows, float stepX, float stepY, float radius, Color color)
        {
            using (SolidBrush brush = new SolidBrush(color))
            {
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        float x = startX + c * stepX;
                        float y = startY + r * stepY;
                        graphics.FillEllipse(brush, x - radius, y - radius, radius * 2f, radius * 2f);
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------------------------------
    // 01 · 素笺朱砂：宣纸暖底、朱砂小印、淡赭日轮与宋式边框。
    // ------------------------------------------------------------------------------------------
    internal sealed class XuanPaperTheme : PosterThemeBase
    {
        private static readonly PosterLayoutSpec ThemeLayout = BuildLayout();

        private static PosterLayoutSpec BuildLayout()
        {
            PosterLayoutSpec spec = new PosterLayoutSpec();
            spec.TitleArea = new RectangleF(126f, 228f, 828f, 194f);
            spec.BodyArea = new RectangleF(130f, 472f, 822f, 800f);
            spec.TitleFamily = UiFonts.TitleFamilyName;
            spec.BodyFamily = UiFonts.BodyFamilyName;
            spec.TitleStyle = FontStyle.Bold;
            spec.BodyStyle = FontStyle.Regular;
            spec.TitleFontMax = 80f;
            spec.TitleFontMin = 44f;
            spec.BodyFontMax = 46f;
            spec.BodyFontMin = 30f;
            spec.TitleLineHeightFactor = 1.16f;
            spec.BodyLineHeightFactor = 1.72f;
            spec.StanzaGapFactor = 0.56f;
            spec.TitleMaxLines = 2;
            spec.PreferredRowsPerPage = 13;
            spec.CenterTitle = false;
            return spec;
        }

        public override string Id { get { return "xuan"; } }
        public override string Name { get { return "素笺朱砂"; } }
        public override string Tagline { get { return "宣纸暖底、朱砂小印，给慢句子"; } }
        public override Color Swatch { get { return Rgb(241, 231, 212); } }
        public override Color SwatchSecondary { get { return Rgb(176, 70, 46); } }
        public override PosterLayoutSpec Layout { get { return ThemeLayout; } }

        public override void Render(Graphics graphics, PosterDocument document, int pageIndex)
        {
            Color ink = Rgb(37, 51, 45);
            Color inkSoft = Rgb(106, 101, 86);
            Color accent = Rgb(176, 70, 46);
            Color accentDark = Rgb(132, 50, 33);
            Color paperTop = Rgb(251, 245, 233);
            Color paperBottom = Rgb(239, 228, 208);

            FillGradientRectangle(graphics, new RectangleF(0, 0, PosterRenderer.Width, PosterRenderer.Height), paperTop, paperBottom, 90f);

            // 细纸纹：细小深色与浅色噪点，保持低对比。
            DrawGrain(graphics, 4211, 640, 15, Rgb(90, 70, 46), Rgb(255, 252, 242));

            // 右上淡赭日轮与两圈细环。
            float sunX = 908f;
            float sunY = 164f;
            using (Pen haloOuter = new Pen(Alpha(accent, 30), 1.3f))
            using (Pen haloInner = new Pen(Alpha(accent, 58), 1.6f))
            {
                graphics.DrawEllipse(haloOuter, sunX - 104f, sunY - 104f, 208f, 208f);
                graphics.DrawEllipse(haloInner, sunX - 81f, sunY - 81f, 162f, 162f);
            }

            RectangleF sunBounds = new RectangleF(sunX - 56f, sunY - 56f, 112f, 112f);
            using (LinearGradientBrush sunBrush = new LinearGradientBrush(sunBounds, Rgb(231, 183, 155), Rgb(200, 121, 94), 52f))
            {
                graphics.FillEllipse(sunBrush, sunBounds);
            }

            using (SolidBrush accentDot = new SolidBrush(accent))
            using (SolidBrush goldDot = new SolidBrush(Rgb(177, 145, 90)))
            {
                graphics.FillEllipse(accentDot, 977f, 217f, 8f, 8f);
                graphics.FillEllipse(goldDot, 832f, 207f, 6f, 6f);
            }

            // 宋式边框：一粗一细。
            using (Pen outerFrame = new Pen(Alpha(Rgb(127, 106, 78), 125), 1.6f))
            using (Pen innerFrame = new Pen(Alpha(Rgb(127, 106, 78), 55), 1f))
            {
                graphics.DrawRectangle(outerFrame, 42f, 42f, 995f, 1355f);
                graphics.DrawRectangle(innerFrame, 54f, 54f, 971f, 1331f);
            }

            // 四角小折线。
            using (Pen cornerPen = new Pen(Alpha(accent, 115), 1.8f))
            {
                DrawCorner(graphics, cornerPen, 68f, 68f, 1f, 1f);
                DrawCorner(graphics, cornerPen, 1011f, 68f, -1f, 1f);
                DrawCorner(graphics, cornerPen, 68f, 1371f, 1f, -1f);
                DrawCorner(graphics, cornerPen, 1011f, 1371f, -1f, -1f);
            }

            // 朱砂小印：竖排“浮辞”二字。
            RectangleF seal = new RectangleF(126f, 107f, 52f, 52f);
            using (GraphicsPath sealPath = PosterShapes.RoundRect(seal, 6f))
            using (SolidBrush sealBrush = new SolidBrush(accent))
            {
                graphics.FillPath(sealBrush, sealPath);
            }

            using (Pen sealRing = new Pen(Alpha(Rgb(255, 245, 228), 72), 1f))
            using (GraphicsPath ringPath = PosterShapes.RoundRect(new RectangleF(130f, 111f, 44f, 44f), 3.5f))
            {
                graphics.DrawPath(sealRing, ringPath);
            }

            Font sealFont = PosterFonts.Get(UiFonts.TitleFamilyName, 23f, FontStyle.Bold);
            Color cream = Rgb(255, 246, 228);
            PosterText.DrawPoint(graphics, "浮", sealFont, cream, 152f, 121f, StringAlignment.Center);
            PosterText.DrawPoint(graphics, "辞", sealFont, cream, 152f, 144f, StringAlignment.Center);

            // 页眉小字
            PosterText.DrawInRect(graphics, "现代诗笺", PosterFonts.Get(UiFonts.UiFamilyName, 21f, FontStyle.Bold), ink,
                new RectangleF(194f, 107f, 360f, 28f), StringAlignment.Near);
            PosterText.DrawInRect(graphics, "FUSHI POETRY NOTES  ·  VOL. 01",
                PosterFonts.Get(UiFonts.NumberFamilyName, 14.5f, FontStyle.Regular), inkSoft,
                new RectangleF(195f, 137f, 500f, 22f), StringAlignment.Near);

            // 标题左侧的一竖朱砂，长度随标题实际行数。
            float titleBlockHeight = document.TitleLines.Length * document.TitleLineHeight;
            using (SolidBrush ruleBrush = new SolidBrush(Alpha(accent, 175)))
            {
                PointF[] rulePoints = new PointF[]
                {
                    new PointF(111f, 236f),
                    new PointF(114f, 228f + 8f),
                    new PointF(114f, 228f + titleBlockHeight - 10f),
                    new PointF(111f, 228f + titleBlockHeight - 14f)
                };
                graphics.FillPolygon(ruleBrush, rulePoints);
            }

            DrawTitleLines(graphics, document, ink, 0f, 0f);
            DrawBodyLines(graphics, document, pageIndex, ink, 0f, 0f);

            // 页脚
            using (Pen footerLine = new Pen(Alpha(Rgb(127, 106, 78), 95), 1.2f))
            {
                graphics.DrawLine(footerLine, 126f, 1309f, 954f, 1309f);
            }

            PosterText.DrawInRect(graphics, "浮辞 · 素笺朱砂", PosterFonts.Get(UiFonts.UiFamilyName, 19.5f, FontStyle.Bold), inkSoft,
                new RectangleF(126f, 1318f, 500f, 36f), StringAlignment.Near);
            PosterText.DrawRight(graphics, PageCounter(document, pageIndex, false),
                PosterFonts.Get(UiFonts.NumberFamilyName, 20f, FontStyle.Bold), accentDark,
                new RectangleF(700f, 1318f, 254f, 36f));
        }

        private static void DrawCorner(Graphics graphics, Pen pen, float x, float y, float dx, float dy)
        {
            graphics.DrawLine(pen, x, y, x + 16f * dx, y);
            graphics.DrawLine(pen, x, y, x, y + 16f * dy);
            graphics.FillEllipse(pen.Brush, x - 2.5f, y - 2.5f, 5f, 5f);
        }
    }

    // ------------------------------------------------------------------------------------------
    // 02 · 夜航星图：靛蓝夜空、月牙、星尘与细金线。
    // ------------------------------------------------------------------------------------------
    internal sealed class NightVoyageTheme : PosterThemeBase
    {
        private static readonly PosterLayoutSpec ThemeLayout = BuildLayout();

        private static PosterLayoutSpec BuildLayout()
        {
            PosterLayoutSpec spec = new PosterLayoutSpec();
            spec.TitleArea = new RectangleF(104f, 272f, 872f, 174f);
            spec.BodyArea = new RectangleF(134f, 500f, 812f, 780f);
            spec.TitleFamily = UiFonts.TitleFamilyName;
            spec.BodyFamily = UiFonts.BodyFamilyName;
            spec.TitleStyle = FontStyle.Bold;
            spec.BodyStyle = FontStyle.Regular;
            spec.TitleFontMax = 76f;
            spec.TitleFontMin = 42f;
            spec.BodyFontMax = 44f;
            spec.BodyFontMin = 30f;
            spec.TitleLineHeightFactor = 1.17f;
            spec.BodyLineHeightFactor = 1.76f;
            spec.StanzaGapFactor = 0.58f;
            spec.TitleMaxLines = 2;
            spec.PreferredRowsPerPage = 13;
            spec.CenterTitle = true;
            return spec;
        }

        public override string Id { get { return "night"; } }
        public override string Name { get { return "夜航星图"; } }
        public override string Tagline { get { return "靛蓝星夜、月牙星轨，安静又辽阔"; } }
        public override Color Swatch { get { return Rgb(12, 30, 47); } }
        public override Color SwatchSecondary { get { return Rgb(223, 191, 125); } }
        public override PosterLayoutSpec Layout { get { return ThemeLayout; } }

        public override void Render(Graphics graphics, PosterDocument document, int pageIndex)
        {
            Color gold = Rgb(222, 189, 122);
            Color cream = Rgb(247, 239, 220);
            Color bodyColor = Rgb(226, 235, 233);
            Color inkGold = Rgb(196, 170, 118);

            FillGradientRectangle(graphics, new RectangleF(0, 0, PosterRenderer.Width, PosterRenderer.Height),
                Rgb(6, 20, 35), Rgb(19, 49, 68), 90f);

            float moonX = 876f;
            float moonY = 166f;
            using (GraphicsPath glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse(moonX - 290f, moonY - 290f, 580f, 580f);
                using (PathGradientBrush glow = new PathGradientBrush(glowPath))
                {
                    glow.CenterPoint = new PointF(moonX, moonY);
                    glow.CenterColor = Color.FromArgb(88, 242, 207, 132);
                    glow.SurroundColors = new Color[] { Color.FromArgb(0, 242, 207, 132) };
                    glow.FocusScales = new PointF(0.18f, 0.18f);
                    graphics.FillPath(glow, glowPath);
                }
            }

            // 星尘：固定种子，保证同一张海报每次渲染一致。
            Random random = new Random(202612);
            using (SolidBrush starWarm = new SolidBrush(Color.FromArgb(160, 250, 239, 215)))
            using (SolidBrush starCool = new SolidBrush(Color.FromArgb(105, 191, 220, 240)))
            using (SolidBrush starGold = new SolidBrush(Color.FromArgb(145, 234, 202, 140)))
            {
                SolidBrush[] starBrushes = new SolidBrush[] { starWarm, starCool, starGold };
                for (int i = 0; i < 175; i++)
                {
                    float x = (float)random.NextDouble() * 1080f;
                    float y = (float)random.NextDouble() * 1440f;
                    float size = 0.9f + (float)random.NextDouble() * 2.3f;
                    if (i % 7 == 0) size += 1.4f;
                    graphics.FillEllipse(starBrushes[random.Next(starBrushes.Length)], x, y, size, size);
                }
            }

            DrawSparkle(graphics, 170f, 184f, 10f, Alpha(gold, 185), 1.6f);
            DrawSparkle(graphics, 776f, 118f, 8f, Alpha(cream, 180), 1.5f);
            DrawSparkle(graphics, 955f, 362f, 7f, Alpha(gold, 155), 1.4f);
            DrawSparkle(graphics, 124f, 1088f, 8f, Alpha(gold, 135), 1.4f);
            DrawSparkle(graphics, 973f, 1190f, 9f, Alpha(cream, 140), 1.4f);

            // 左上方一组星座连线。
            PointF[] constellation = new PointF[]
            {
                new PointF(136f, 244f), new PointF(206f, 204f), new PointF(274f, 252f),
                new PointF(350f, 222f), new PointF(402f, 262f)
            };
            using (Pen linkPen = new Pen(Alpha(gold, 45), 1.2f))
            using (SolidBrush nodeBrush = new SolidBrush(Alpha(cream, 190)))
            using (Pen nodeRing = new Pen(Alpha(gold, 120), 1.2f))
            {
                for (int i = 0; i + 1 < constellation.Length; i++) graphics.DrawLine(linkPen, constellation[i], constellation[i + 1]);
                for (int i = 0; i < constellation.Length; i++)
                {
                    float r = i == 1 ? 4.5f : 3f;
                    graphics.FillEllipse(nodeBrush, constellation[i].X - r, constellation[i].Y - r, r * 2f, r * 2f);
                    if (i == 1) graphics.DrawEllipse(nodeRing, constellation[i].X - 9f, constellation[i].Y - 9f, 18f, 18f);
                }
            }

            // 月牙：由两个圆组成，区域挖空后以渐变填色。
            float moonRadius = 62f;
            RectangleF moonFull = new RectangleF(moonX - moonRadius, moonY - moonRadius, moonRadius * 2f, moonRadius * 2f);
            RectangleF moonCut = new RectangleF(moonX - 23f - moonRadius, moonY - 9f - moonRadius, moonRadius * 2f, moonRadius * 2f);
            using (GraphicsPath fullPath = new GraphicsPath())
            using (GraphicsPath cutPath = new GraphicsPath())
            {
                fullPath.AddEllipse(moonFull);
                cutPath.AddEllipse(moonCut);
                using (Region moonRegion = new Region(fullPath))
                {
                    moonRegion.Exclude(cutPath);
                    graphics.SetClip(moonRegion, CombineMode.Replace);
                    using (LinearGradientBrush moonBrush = new LinearGradientBrush(moonFull, Rgb(255, 244, 210), Rgb(218, 180, 111), 55f))
                    {
                        graphics.FillEllipse(moonBrush, moonFull);
                    }

                    using (SolidBrush dimple = new SolidBrush(Color.FromArgb(28, 142, 103, 58)))
                    {
                        graphics.FillEllipse(dimple, moonX + 12f, moonY - 23f, 13f, 10f);
                        graphics.FillEllipse(dimple, moonX + 2f, moonY + 12f, 19f, 15f);
                    }
                }

                graphics.ResetClip();
            }

            using (Pen moonOrbit = new Pen(Alpha(gold, 70), 1.6f))
            using (Pen moonOrbitDashed = new Pen(Alpha(gold, 32), 1.1f))
            {
                moonOrbitDashed.DashStyle = DashStyle.Dash;
                graphics.DrawEllipse(moonOrbit, moonX - 84f, moonY - 84f, 168f, 168f);
                graphics.DrawEllipse(moonOrbitDashed, moonX - 105f, moonY - 105f, 210f, 210f);
            }

            DrawSparkle(graphics, moonX + 43f, moonY - 37f, 9f, Alpha(cream, 230), 1.6f);

            // 页眉
            PosterText.DrawInRect(graphics, "浮 辞  ·  夜 航 星 图", PosterFonts.Get(UiFonts.UiFamilyName, 20f, FontStyle.Bold),
                Alpha(gold, 220), new RectangleF(112f, 88f, 560f, 34f), StringAlignment.Near);
            using (Pen topLine = new Pen(Alpha(gold, 54), 1.2f))
            {
                graphics.DrawLine(topLine, 112f, 132f, 766f, 132f);
            }

            DrawTitleLines(graphics, document, cream, 0f, 0f);
            using (SolidBrush dot = new SolidBrush(Alpha(gold, 155)))
            using (Pen tinyLine = new Pen(Alpha(gold, 75), 1.2f))
            {
                graphics.FillEllipse(dot, 535f, 452f, 10f, 10f);
                graphics.DrawLine(tinyLine, 300f, 457f, 516f, 457f);
                graphics.DrawLine(tinyLine, 554f, 457f, 780f, 457f);
            }

            // 正文左侧的星光细线
            using (Pen sideLine = new Pen(Alpha(gold, 65), 1.4f))
            {
                graphics.DrawLine(sideLine, 102f, 510f, 102f, 1272f);
            }

            DrawSparkle(graphics, 102f, 500f, 6.5f, Alpha(gold, 190), 1.4f);
            DrawBodyLines(graphics, document, pageIndex, bodyColor, 0f, 0f);

            // 页脚
            using (Pen footerLine = new Pen(Alpha(gold, 60), 1.2f))
            {
                graphics.DrawLine(footerLine, 112f, 1314f, 968f, 1314f);
            }

            DrawSparkle(graphics, 121f, 1338f, 6f, Alpha(gold, 190), 1.3f);
            PosterText.DrawInRect(graphics, "浮辞 · 夜航星图", PosterFonts.Get(UiFonts.UiFamilyName, 19f, FontStyle.Regular),
                inkGold, new RectangleF(138f, 1318f, 480f, 36f), StringAlignment.Near);
            PosterText.DrawRight(graphics, PageCounter(document, pageIndex, false),
                PosterFonts.Get(UiFonts.NumberFamilyName, 19.5f, FontStyle.Bold), Rgb(229, 203, 151),
                new RectangleF(700f, 1318f, 268f, 36f));
        }
    }

    // ------------------------------------------------------------------------------------------
    // 03 · 奶油来信：奶油底、陶土色信封头、鼠尾草绿邮戳，现代编辑风。
    // ------------------------------------------------------------------------------------------
    internal sealed class ButterLetterTheme : PosterThemeBase
    {
        private static readonly PosterLayoutSpec ThemeLayout = BuildLayout();

        private static PosterLayoutSpec BuildLayout()
        {
            PosterLayoutSpec spec = new PosterLayoutSpec();
            spec.TitleArea = new RectangleF(118f, 142f, 744f, 172f);
            spec.BodyArea = new RectangleF(128f, 420f, 826f, 806f);
            spec.TitleFamily = UiFonts.UiFamilyName;
            spec.BodyFamily = UiFonts.UiFamilyName;
            spec.TitleStyle = FontStyle.Bold;
            spec.BodyStyle = FontStyle.Regular;
            spec.TitleFontMax = 72f;
            spec.TitleFontMin = 40f;
            spec.BodyFontMax = 42f;
            spec.BodyFontMin = 30f;
            spec.TitleLineHeightFactor = 1.12f;
            spec.BodyLineHeightFactor = 1.78f;
            spec.StanzaGapFactor = 0.60f;
            spec.TitleMaxLines = 2;
            spec.PreferredRowsPerPage = 13;
            spec.CenterTitle = false;
            return spec;
        }

        public override string Id { get { return "letter"; } }
        public override string Name { get { return "奶油来信"; } }
        public override string Tagline { get { return "奶油底、陶土信笺，清新日常"; } }
        public override Color Swatch { get { return Rgb(250, 241, 226); } }
        public override Color SwatchSecondary { get { return Rgb(207, 106, 77); } }
        public override PosterLayoutSpec Layout { get { return ThemeLayout; } }

        public override void Render(Graphics graphics, PosterDocument document, int pageIndex)
        {
            Color ink = Rgb(32, 53, 46);
            Color inkSoft = Rgb(87, 105, 94);
            Color terracotta = Rgb(206, 104, 77);
            Color terracottaDark = Rgb(180, 81, 58);
            Color cream = Rgb(255, 248, 234);
            Color mustard = Rgb(239, 188, 94);
            Color moss = Rgb(52, 87, 74);
            Color sage = Rgb(159, 179, 153);

            FillGradientRectangle(graphics, new RectangleF(0, 0, PosterRenderer.Width, PosterRenderer.Height),
                Rgb(252, 245, 232), Rgb(246, 235, 216), 90f);
            DrawGrain(graphics, 8117, 520, 14, Rgb(109, 82, 48), Rgb(255, 252, 244));

            // 信封头：先画一层错位淡影，再画圆角色块。
            RectangleF header = new RectangleF(62f, 64f, 956f, 292f);
            using (GraphicsPath shadowPath = PosterShapes.RoundRect(new RectangleF(header.X, header.Y + 12f, header.Width, header.Height), 38f))
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(26, 31, 45, 42)))
            {
                graphics.FillPath(shadowBrush, shadowPath);
            }

            using (GraphicsPath headerPath = PosterShapes.RoundRect(header, 38f))
            {
                FillGradientPath(graphics, headerPath, header, Rgb(218, 119, 89), Rgb(193, 87, 62), 15f);

                // 信封头右侧的邮戳圆环与芥末黄小太阳，全部裁在圆角内。
                using (Region oldClip = graphics.Clip)
                {
                    graphics.SetClip(headerPath);
                    using (Pen ringOne = new Pen(Alpha(cream, 48), 2.4f))
                    using (Pen ringTwo = new Pen(Alpha(cream, 28), 1.6f))
                    {
                        graphics.DrawEllipse(ringOne, 850f, 92f, 172f, 172f);
                        graphics.DrawEllipse(ringTwo, 824f, 66f, 224f, 224f);
                    }

                    using (SolidBrush sunBrush = new SolidBrush(mustard))
                    {
                        graphics.FillEllipse(sunBrush, 912f, 110f, 47f, 47f);
                    }

                    DrawDotsPattern(graphics, 756f, 266f, 3, 3, 17f, 17f, 2.8f, Alpha(cream, 74));
                    graphics.Clip = oldClip;
                }
            }

            PosterText.DrawInRect(graphics, "浮辞 · 今日诗笺", PosterFonts.Get(UiFonts.UiFamilyName, 21f, FontStyle.Bold),
                Alpha(cream, 248), new RectangleF(118f, 98f, 420f, 30f), StringAlignment.Near);
            PosterText.DrawRight(graphics, "POETRY NOTE  /  VOL. 01", PosterFonts.Get(UiFonts.NumberFamilyName, 15.5f, FontStyle.Regular),
                Alpha(cream, 200), new RectangleF(520f, 98f, 328f, 30f));

            DrawTitleLines(graphics, document, cream, 0f, 0f);

            // 正文左侧的“邮票边”点线。
            using (Pen marginLine = new Pen(Alpha(terracotta, 90), 2.4f))
            {
                marginLine.DashStyle = DashStyle.Dash;
                marginLine.DashPattern = new float[] { 1.2f, 5.2f };
                marginLine.StartCap = LineCap.Round;
                marginLine.EndCap = LineCap.Round;
                graphics.DrawLine(marginLine, 92f, 446f, 92f, 1204f);
            }

            using (SolidBrush marginDot = new SolidBrush(terracotta))
            {
                graphics.FillEllipse(marginDot, 86.5f, 424f, 11f, 11f);
            }

            DrawBodyLines(graphics, document, pageIndex, ink, 0f, 0f);

            // 右下角一枚略微倾斜的鼠尾草绿小贴纸。
            GraphicsState state = graphics.Save();
            try
            {
                float stickerX = 795f;
                float stickerY = 1238f;
                float stickerW = 160f;
                float stickerH = 44f;
                graphics.TranslateTransform(stickerX + stickerW / 2f, stickerY + stickerH / 2f);
                graphics.RotateTransform(-4f);
                RectangleF local = new RectangleF(-stickerW / 2f, -stickerH / 2f, stickerW, stickerH);
                using (GraphicsPath stickerPath = PosterShapes.RoundRect(local, 13f))
                using (SolidBrush stickerBrush = new SolidBrush(moss))
                {
                    graphics.FillPath(stickerBrush, stickerPath);
                }

                PosterText.DrawCentered(graphics, "把词藻寄给你", PosterFonts.Get(UiFonts.UiFamilyName, 18.5f, FontStyle.Bold),
                    cream, local);
            }
            finally
            {
                graphics.Restore(state);
            }

            // 页脚
            using (Pen footerLine = new Pen(Alpha(Rgb(126, 114, 93), 86), 1.2f))
            {
                graphics.DrawLine(footerLine, 126f, 1306f, 954f, 1306f);
            }

            PosterText.DrawInRect(graphics, "浮辞 · 奶油来信", PosterFonts.Get(UiFonts.UiFamilyName, 19.5f, FontStyle.Bold), inkSoft,
                new RectangleF(126f, 1318f, 460f, 36f), StringAlignment.Near);

            RectangleF pagePill = new RectangleF(846f, 1318f, 108f, 34f);
            using (GraphicsPath pillPath = PosterShapes.RoundRect(pagePill, 17f))
            using (SolidBrush pillFill = new SolidBrush(Rgb(244, 232, 214)))
            using (Pen pillBorder = new Pen(Alpha(Rgb(151, 127, 95), 80), 1.2f))
            {
                graphics.FillPath(pillFill, pillPath);
                graphics.DrawPath(pillBorder, pillPath);
            }

            PosterText.DrawCentered(graphics, PageCounter(document, pageIndex, false), PosterFonts.Get(UiFonts.NumberFamilyName, 17.5f, FontStyle.Bold),
                terracottaDark, pagePill);
        }
    }

    // ------------------------------------------------------------------------------------------
    // 04 · 午夜波普：钴蓝底、柠檬黄太阳、奶油色标签卡，醒目拼贴。
    // ------------------------------------------------------------------------------------------
    internal sealed class MidnightPopTheme : PosterThemeBase
    {
        private static readonly PosterLayoutSpec ThemeLayout = BuildLayout();

        private static PosterLayoutSpec BuildLayout()
        {
            PosterLayoutSpec spec = new PosterLayoutSpec();
            spec.TitleArea = new RectangleF(84f, 164f, 760f, 266f);
            spec.BodyArea = new RectangleF(132f, 548f, 784f, 650f);
            spec.TitleFamily = UiFonts.UiFamilyName;
            spec.BodyFamily = UiFonts.UiFamilyName;
            spec.TitleStyle = FontStyle.Bold;
            spec.BodyStyle = FontStyle.Regular;
            spec.TitleFontMax = 90f;
            spec.TitleFontMin = 48f;
            spec.BodyFontMax = 38f;
            spec.BodyFontMin = 28f;
            spec.TitleLineHeightFactor = 1.08f;
            spec.BodyLineHeightFactor = 1.72f;
            spec.StanzaGapFactor = 0.52f;
            spec.TitleMaxLines = 2;
            spec.PreferredRowsPerPage = 10;
            spec.CenterTitle = false;
            return spec;
        }

        public override string Id { get { return "pop"; } }
        public override string Name { get { return "午夜波普"; } }
        public override string Tagline { get { return "钴蓝撞柠檬黄，朋友圈里一眼看见"; } }
        public override Color Swatch { get { return Rgb(27, 55, 184); } }
        public override Color SwatchSecondary { get { return Rgb(230, 242, 106); } }
        public override PosterLayoutSpec Layout { get { return ThemeLayout; } }

        public override void Render(Graphics graphics, PosterDocument document, int pageIndex)
        {
            Color cobalt = Rgb(27, 55, 184);
            Color cobaltDeep = Rgb(15, 36, 139);
            Color ink = Rgb(20, 33, 61);
            Color cream = Rgb(255, 247, 228);
            Color lime = Rgb(230, 242, 106);
            Color coral = Rgb(255, 107, 74);

            FillGradientRectangle(graphics, new RectangleF(0, 0, PosterRenderer.Width, PosterRenderer.Height), cobalt, cobaltDeep, 115f);

            // 右上角柠檬黄大太阳，粗墨边。
            using (SolidBrush sunFill = new SolidBrush(lime))
            using (Pen sunOutline = new Pen(ink, 8f))
            {
                graphics.FillEllipse(sunFill, 842f, 6f, 208f, 208f);
                graphics.DrawEllipse(sunOutline, 842f, 6f, 208f, 208f);
            }

            DrawFourPointStar(graphics, 945f, 108f, 42f, ink, ink, 0f);
            using (SolidBrush smallCoral = new SolidBrush(coral))
            {
                graphics.FillEllipse(smallCoral, 893f, 52f, 17f, 17f);
            }

            // 左上品牌条
            string brand = "浮辞 · 午夜波普";
            Font brandFont = PosterFonts.Get(UiFonts.UiFamilyName, 20f, FontStyle.Bold);
            float brandWidth = PosterText.MeasureWidth(graphics, brand, brandFont);
            RectangleF chip = new RectangleF(76f, 62f, brandWidth + 42f, 42f);
            using (GraphicsPath chipPath = PosterShapes.RoundRect(chip, 10f))
            using (SolidBrush chipFill = new SolidBrush(ink))
            {
                graphics.FillPath(chipFill, chipPath);
            }

            PosterText.DrawCentered(graphics, brand, brandFont, lime, chip);
            PosterText.DrawInRect(graphics, "FUSHI POP PRESS", PosterFonts.Get(UiFonts.UiFamilyName, 15f, FontStyle.Bold),
                Alpha(cream, 220), new RectangleF(chip.Right + 16f, 70f, 280f, 28f), StringAlignment.Near);

            // 标题上方的小装饰：珊瑚点与柠檬黄小十字。
            using (SolidBrush coralDot = new SolidBrush(coral))
            {
                graphics.FillEllipse(coralDot, 86f, 458f, 16f, 16f);
            }

            DrawSparkle(graphics, 800f, 470f, 12f, lime, 3f);

            // 奶油色标签卡：错位墨色阴影 + 粗墨边。
            RectangleF cardShadow = new RectangleF(76f, 512f, 952f, 780f);
            RectangleF card = new RectangleF(64f, 494f, 952f, 780f);
            using (GraphicsPath shadowPath = PosterShapes.RoundRect(cardShadow, 30f))
            using (SolidBrush shadowBrush = new SolidBrush(ink))
            {
                graphics.FillPath(shadowBrush, shadowPath);
            }

            using (GraphicsPath cardPath = PosterShapes.RoundRect(card, 30f))
            using (SolidBrush cardBrush = new SolidBrush(cream))
            using (Pen cardPen = new Pen(ink, 6f))
            {
                graphics.FillPath(cardBrush, cardPath);
                graphics.DrawPath(cardPen, cardPath);
            }

            // 卡片右上角的柠檬黄五角星贴纸。
            DrawFivePointStar(graphics, 952f, 517f, 48f, -14f, lime, ink, 6f);

            DrawTitleLines(graphics, document, Rgb(255, 250, 237), 0f, 0f);
            DrawBodyLines(graphics, document, pageIndex, ink, 0f, 0f);

            // 卡片右下角的迷你页码，同时兜住正文较短时的留白。
            PosterText.DrawRight(graphics, "— 浮辞 —", PosterFonts.Get(UiFonts.UiFamilyName, 15f, FontStyle.Bold),
                Color.FromArgb(145, 89, 91, 74), new RectangleF(760f, 1220f, 206f, 28f));

            // 页脚
            PosterText.DrawInRect(graphics, "浮辞 · 午夜波普", PosterFonts.Get(UiFonts.UiFamilyName, 21f, FontStyle.Bold),
                cream, new RectangleF(92f, 1318f, 540f, 40f), StringAlignment.Near);
            using (SolidBrush footerDot = new SolidBrush(lime))
            {
                graphics.FillEllipse(footerDot, 320f, 1333f, 10f, 10f);
            }

            RectangleF pagePill = new RectangleF(850f, 1314f, 138f, 44f);
            using (GraphicsPath pagePath = PosterShapes.RoundRect(pagePill, 22f))
            using (SolidBrush pageFill = new SolidBrush(lime))
            {
                graphics.FillPath(pageFill, pagePath);
            }

            PosterText.DrawCentered(graphics, PageCounter(document, pageIndex, false), PosterFonts.Get(UiFonts.NumberFamilyName, 19f, FontStyle.Bold),
                ink, pagePill);
        }
    }
}
