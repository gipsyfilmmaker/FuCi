using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace FuCi.Desktop
{
    internal static class Palette
    {
        public static readonly Color Canvas = Color.FromArgb(241, 235, 221);
        public static readonly Color Paper = Color.FromArgb(255, 252, 245);
        public static readonly Color PaperSoft = Color.FromArgb(247, 241, 229);
        public static readonly Color Ink = Color.FromArgb(31, 45, 42);
        public static readonly Color InkSoft = Color.FromArgb(82, 96, 89);
        public static readonly Color Muted = Color.FromArgb(117, 119, 107);
        public static readonly Color Border = Color.FromArgb(222, 212, 194);
        public static readonly Color BorderSoft = Color.FromArgb(235, 227, 213);
        public static readonly Color Accent = Color.FromArgb(176, 70, 46);
        public static readonly Color AccentDark = Color.FromArgb(139, 52, 31);
        public static readonly Color AccentSoft = Color.FromArgb(248, 232, 222);
        public static readonly Color Moss = Color.FromArgb(53, 87, 75);
        public static readonly Color MossDark = Color.FromArgb(40, 69, 59);
        public static readonly Color MossSoft = Color.FromArgb(229, 238, 232);
        public static readonly Color Gold = Color.FromArgb(177, 145, 90);
        public static readonly Color GoldSoft = Color.FromArgb(239, 231, 213);
        public static readonly Color Track = Color.FromArgb(232, 223, 208);
        public static readonly Color DisabledText = Color.FromArgb(170, 165, 152);
        public static readonly Color Cream = Color.FromArgb(255, 247, 230);
    }

    /// <summary>
    /// 以 96 DPI 为设计基准手动缩放像素尺寸；字体用磅值，随系统 DPI 自动放大。
    /// 程序清单声明 system DPI aware，启动时读取一次系统 DPI。
    /// </summary>
    internal static class UiScale
    {
        public static float Factor = 1f;

        public static int S(float logicalPixels)
        {
            return (int)Math.Round(logicalPixels * Factor);
        }

        public static float SF(float logicalPixels)
        {
            return logicalPixels * Factor;
        }
    }

    internal static class UiFonts
    {
        private static readonly string UiFamily;
        private static readonly string TitleFamily;
        private static readonly string BodyFamily;
        private static readonly string NumberFamily;
        private static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>();

        static UiFonts()
        {
            HashSet<string> installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (InstalledFontCollection collection = new InstalledFontCollection())
            {
                for (int i = 0; i < collection.Families.Length; i++)
                {
                    installed.Add(collection.Families[i].Name);
                }
            }

            UiFamily = Pick(installed, new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans SC", "DengXian", "SimSun" });
            TitleFamily = Pick(installed, new string[] { "STKaiti", "KaiTi", "FangSong", "SimSun", "Microsoft YaHei UI", "Microsoft YaHei" });
            BodyFamily = Pick(installed, new string[] { "FangSong", "STFangsong", "KaiTi", "SimSun", "Microsoft YaHei UI", "Microsoft YaHei" });
            NumberFamily = Pick(installed, new string[] { "Georgia", "Cambria", "Times New Roman", "Microsoft YaHei UI" });
        }

        private static string Pick(HashSet<string> installed, string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (installed.Contains(candidates[i])) return candidates[i];
            }

            return FontFamily.GenericSansSerif.Name;
        }

        private static Font Get(string key, string family, float size, FontStyle style)
        {
            string cacheKey = key + "|" + family + "|" + size.ToString("R", CultureInfo.InvariantCulture) + "|" + ((int)style);
            Font font;
            if (!Cache.TryGetValue(cacheKey, out font))
            {
                font = new Font(family, size, style, GraphicsUnit.Point);
                Cache[cacheKey] = font;
            }

            return font;
        }

        public static Font Ui(float size, FontStyle style)
        {
            return Get("ui", UiFamily, size, style);
        }

        public static Font Title(float size, FontStyle style)
        {
            return Get("title", TitleFamily, size, style);
        }

        public static Font Body(float size, FontStyle style)
        {
            return Get("body", BodyFamily, size, style);
        }

        public static Font Number(float size, FontStyle style)
        {
            return Get("num", NumberFamily, size, style);
        }

        public static string BodyFamilyName
        {
            get { return BodyFamily; }
        }

        public static string TitleFamilyName
        {
            get { return TitleFamily; }
        }

        public static string UiFamilyName
        {
            get { return UiFamily; }
        }

        public static string NumberFamilyName
        {
            get { return NumberFamily; }
        }
    }

    internal static class PaintHelper
    {
        public static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 0.1f)
            {
                path.AddRectangle(bounds);
                path.CloseFigure();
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

        public static void FillRounded(Graphics graphics, RectangleF bounds, float radius, Color color)
        {
            if (bounds.Width <= 0.1f || bounds.Height <= 0.1f) return;
            using (GraphicsPath path = RoundedRectangle(bounds, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                graphics.FillPath(brush, path);
            }
        }

        public static void DrawRounded(Graphics graphics, RectangleF bounds, float radius, Color color, float width)
        {
            if (bounds.Width <= 0.1f || bounds.Height <= 0.1f || width <= 0f) return;
            using (GraphicsPath path = RoundedRectangle(bounds, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.LineJoin = LineJoin.Round;
                graphics.DrawPath(pen, path);
            }
        }

        public static Color Mix(Color first, Color second, float amount)
        {
            amount = Math.Max(0f, Math.Min(1f, amount));
            return Color.FromArgb(
                (int)Math.Round(first.R + (second.R - first.R) * amount),
                (int)Math.Round(first.G + (second.G - first.G) * amount),
                (int)Math.Round(first.B + (second.B - first.B) * amount));
        }

        public static int MeasureTextWidth(Graphics graphics, string text, Font font)
        {
            return TextRenderer.MeasureText(graphics, text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        }

        public static void DrawText(Graphics graphics, string text, Font font, Color color, Rectangle bounds,
            TextFormatFlags flags)
        {
            TextRenderer.DrawText(graphics, text, font, bounds, color, flags | TextFormatFlags.NoPadding);
        }
    }
}
