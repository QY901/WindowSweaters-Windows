using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace WindowSweaters
{
    // Real knit pixels with illustrative window contents, rendered without a desktop capture.
    internal static class ThemePreview
    {
        private static readonly Color Ink = Color.FromArgb(40, 49, 46), Paper = Color.FromArgb(253, 251, 247);
        private static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }
        private static void Round(Graphics g, Color color, float x, float y, float w, float h, float radius)
        {
            using (GraphicsPath path = KnitRenderer.Rounded(new RectangleF(x, y, w, h), radius))
            using (SolidBrush brush = new SolidBrush(color)) g.FillPath(brush, path);
        }
        private static void Text(Graphics g, string text, float size, Color color, float x, float y, bool bold)
        {
            using (Font font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush brush = new SolidBrush(color)) g.DrawString(text, font, brush, x, y);
        }
        private static void Shadow(Graphics g, RectangleF box, int radius)
        {
            for (int i = 30; i >= 1; i--)
                Round(g, Color.FromArgb(2, 29, 42, 35), box.X - i, box.Y - i + 22, box.Width + 2 * i, box.Height + 2 * i, radius + i);
        }
        private static void Background(Graphics g, bool warm)
        {
            using (LinearGradientBrush wash = new LinearGradientBrush(new Rectangle(0, 0, 1000, 1000),
                warm ? Color.FromArgb(245, 235, 221) : Color.FromArgb(226, 236, 227),
                warm ? Color.FromArgb(250, 245, 236) : Color.FromArgb(243, 245, 235), 35f)) g.FillRectangle(wash, 0, 0, 1000, 1000);
            using (Pen ring = new Pen(Color.FromArgb(22, 75, 94, 75), 1.3f))
                for (int i = 0; i < 4; i++) g.DrawEllipse(ring, 440 - i * 62, -320 - i * 62, 840 + i * 124, 840 + i * 124);
            Random random = new Random(27);
            using (SolidBrush grain = new SolidBrush(Color.FromArgb(13, 80, 72, 59)))
                for (int i = 0; i < 6600; i++) g.FillRectangle(grain, random.Next(1000), random.Next(1000), 1, 1);
        }
        private static void Chrome(Graphics g, int x, int y, int w, Color accent)
        {
            Round(g, accent, x + 24, y + 21, 16, 16, 5);
            Round(g, Color.FromArgb(50, accent), x + 52, y + 26, 115, 6, 3);
            using (Pen pen = new Pen(Color.FromArgb(130, Ink), 1.6f))
            {
                g.DrawLine(pen, x + w - 112, y + 29, x + w - 100, y + 29);
                g.DrawRectangle(pen, x + w - 75, y + 23, 10, 10);
                g.DrawLine(pen, x + w - 38, y + 23, x + w - 28, y + 33);
                g.DrawLine(pen, x + w - 28, y + 23, x + w - 38, y + 33);
            }
            using (Pen line = new Pen(Color.FromArgb(18, Ink), 1)) g.DrawLine(line, x, y + 59, x + w, y + 59);
        }
        private static void Album(Graphics g, Rectangle r, bool winter)
        {
            GraphicsState state = g.Save();
            using (GraphicsPath path = KnitRenderer.Rounded(r, 14)) g.SetClip(path);
            using (LinearGradientBrush fill = new LinearGradientBrush(r,
                winter ? Color.FromArgb(41, 83, 69) : Color.FromArgb(181, 77, 58),
                winter ? Color.FromArgb(113, 147, 114) : Color.FromArgb(228, 166, 109), 70f)) g.FillRectangle(fill, r);
            using (SolidBrush moon = new SolidBrush(Color.FromArgb(246, 223, 166))) g.FillEllipse(moon, r.X + r.Width * .62f, r.Y + 30, 58, 58);
            if (winter)
            {
                using (SolidBrush hill = new SolidBrush(Color.FromArgb(148, 170, 142))) g.FillEllipse(hill, r.X - 80, r.Y + r.Height * .65f, r.Width + 160, r.Height);
                for (int i = 0; i < 5; i++)
                {
                    float tx = r.X + 28 + i * 48, ty = r.Bottom - 35, height = 55 + i % 3 * 22;
                    using (SolidBrush tree = new SolidBrush(i % 2 == 0 ? Color.FromArgb(33, 76, 61) : Color.FromArgb(52, 95, 72)))
                        g.FillPolygon(tree, new[] { new PointF(tx, ty - height), new PointF(tx - 25, ty), new PointF(tx + 25, ty) });
                }
                using (SolidBrush snow = new SolidBrush(Color.FromArgb(170, Paper)))
                    for (int i = 0; i < 22; i++) g.FillEllipse(snow, r.X + (i * 59) % r.Width, r.Y + (i * 37) % r.Height, 3, 3);
            }
            else
            {
                using (Pen stem = new Pen(Color.FromArgb(112, 62, 48), 3))
                using (SolidBrush lantern = new SolidBrush(Color.FromArgb(247, 199, 112)))
                    for (int i = 0; i < 3; i++)
                    {
                        int lx = r.X + 45 + i * 78, ly = r.Y + 70 + i % 2 * 45;
                        g.DrawLine(stem, lx, r.Y, lx, ly); g.FillEllipse(lantern, lx - 26, ly - 7, 52, 66);
                        using (Pen rib = new Pen(Color.FromArgb(186, 102, 62), 2)) g.DrawEllipse(rib, lx - 13, ly - 7, 26, 66);
                        g.DrawLine(stem, lx, ly + 58, lx, ly + 84);
                    }
                using (Pen arc = new Pen(Color.FromArgb(55, 253, 233, 186), 2))
                    for (int i = 0; i < 3; i++) g.DrawArc(arc, r.X - 50, r.Bottom - 40 - i * 12, r.Width + 100, 95, 185, 170);
            }
            g.Restore(state);
        }
        private static void Player(Graphics g, int x, int y, int w, int h, bool winter)
        {
            Color accent = winter ? Color.FromArgb(48, 90, 70) : Color.FromArgb(159, 54, 47);
            int art = h - 111; Album(g, new Rectangle(x + 32, y + 82, art, art), winter);
            int left = x + art + 66, available = w - art - 100;
            Text(g, winter ? "Winter hours" : "岁时 · 好景", 29, accent, left, y + 99, true);
            Round(g, Color.FromArgb(42, accent), left + 2, y + 155, available - 45, 8, 4);
            Round(g, Color.FromArgb(25, accent), left + 2, y + 174, available - 86, 7, 3);
            Round(g, Color.FromArgb(25, accent), left + 2, y + 222, available - 4, 4, 2);
            Round(g, accent, left + 2, y + 222, available * .48f, 4, 2);
            using (SolidBrush dot = new SolidBrush(accent)) g.FillEllipse(dot, left + available * .48f, y + 217, 13, 13);
            int cx = left + available / 2, cy = y + 282;
            using (SolidBrush fill = new SolidBrush(accent)) g.FillEllipse(fill, cx - 26, cy - 26, 52, 52);
            using (SolidBrush play = new SolidBrush(Paper)) g.FillPolygon(play, new[] { new Point(cx - 5, cy - 9), new Point(cx - 5, cy + 9), new Point(cx + 10, cy) });
            using (Pen control = new Pen(accent, 2.4f))
            {
                g.DrawLine(control, cx - 66, cy - 7, cx - 66, cy + 7); g.DrawLine(control, cx - 62, cy, cx - 51, cy - 7); g.DrawLine(control, cx - 62, cy, cx - 51, cy + 7);
                g.DrawLine(control, cx + 66, cy - 7, cx + 66, cy + 7); g.DrawLine(control, cx + 62, cy, cx + 51, cy - 7); g.DrawLine(control, cx + 62, cy, cx + 51, cy + 7);
            }
        }
        private static Bitmap Card(string theme)
        {
            bool winter = theme == "Christmas";
            Bitmap image = new Bitmap(1000, 1000, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(image))
            {
                Setup(g); Background(g, !winter);
                Text(g, winter ? "01 / CHRISTMAS" : "02 / 中国风", 21, Color.FromArgb(112, Ink), 96, 105, false);
                GraphicsState state = g.Save();
                g.TranslateTransform(500, 510); g.RotateTransform(winter ? -3 : 3); g.TranslateTransform(-500, -510);
                const int x = 130, y = 285, w = 740, h = 410, band = 48;
                Shadow(g, new RectangleF(x - band, y - band, w + band * 2, h + band * 2), 62);
                using (Bitmap border = KnitRenderer.Border(w, h, band, 14, SeasonalThemes.BaseColor(theme), theme, 6, false)) g.DrawImageUnscaled(border, x - band, y - band);
                Round(g, Paper, x, y, w, h, 14); Chrome(g, x, y, w, SeasonalThemes.BaseColor(theme)); Player(g, x, y, w, h, winter);
                g.Restore(state);
                Color[] colors = SeasonalThemes.Palette(theme, SeasonalThemes.BaseColor(theme), false);
                for (int i = 0; i < 4; i++) using (SolidBrush brush = new SolidBrush(colors[i])) g.FillEllipse(brush, 96 + i * 28, 858, 15, 15);
            }
            return image;
        }
        internal static void Write(string directory)
        {
            Directory.CreateDirectory(directory);
            using (Bitmap christmas = Card("Christmas"))
            using (Bitmap chinese = Card("Chinese"))
            using (Bitmap pair = new Bitmap(2000, 1120, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(pair))
            {
                Setup(g); g.Clear(Paper);
                christmas.Save(Path.Combine(directory, "theme-christmas.png"), ImageFormat.Png); chinese.Save(Path.Combine(directory, "theme-chinese.png"), ImageFormat.Png);
                g.DrawImageUnscaled(christmas, 0, 120); g.DrawImageUnscaled(chinese, 1000, 120);
                Text(g, "Window Sweaters", 38, Ink, 94, 38, true); Text(g, "FOR WINDOWS", 18, Color.FromArgb(125, Ink), 1725, 54, false);
                pair.Save(Path.Combine(directory, "themes-preview.png"), ImageFormat.Png);
            }
            KnitRenderer.ClearCache();
        }
        internal static void WriteGallery(string path)
        {
            using (Bitmap image = new Bitmap(2000, 1120, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(image))
            {
                Setup(g); g.Clear(Color.FromArgb(246, 244, 237));
                Text(g, "The knit collection", 38, Ink, 94, 48, true); Text(g, "10 PATTERNS", 18, Color.FromArgb(125, Ink), 1730, 64, false);
                Color[] yarns = { Color.FromArgb(94, 130, 112), Color.FromArgb(173, 115, 78), Color.FromArgb(96, 118, 150), Color.FromArgb(139, 103, 129), Color.FromArgb(183, 151, 87), Color.FromArgb(171, 92, 111), Color.FromArgb(65, 120, 137), Color.FromArgb(117, 132, 79) };
                string[] names = { "按应用", "锯齿", "菱形", "格纹", "素色", "爱心", "雪花", "条纹", "圣诞", "中国风" };
                for (int i = 0; i < Preferences.Patterns.Length; i++)
                {
                    int left = 94 + i % 5 * 374, top = 184 + i / 5 * 450;
                    string pattern = KnitRenderer.PatternFor(Preferences.Patterns[i], "code");
                    Color yarn = SeasonalThemes.IsTheme(pattern) ? SeasonalThemes.BaseColor(pattern) : yarns[i % yarns.Length];
                    const int sw = 316, sh = 304;
                    Round(g, Color.FromArgb(234, 231, 221), left, top + 8, sw, sh, 22);
                    GraphicsState state = g.Save();
                    using (GraphicsPath clip = KnitRenderer.Rounded(new RectangleF(left, top, sw, sh), 22)) g.SetClip(clip);
                    Round(g, Color.FromArgb(228, 224, 212), left, top, sw, sh, 22);
                    int bx = left + 28, by = top + 29, band = 72;
                    Shadow(g, new RectangleF(bx, by, 500, 430), 86);
                    using (Bitmap border = KnitRenderer.Border(440, 340, band, 14, yarn, pattern, 9, false)) g.DrawImageUnscaled(border, bx, by);
                    Round(g, Paper, bx + band, by + band, 440, 340, 14); Chrome(g, bx + band, by + band, 440, yarn);
                    Round(g, Color.FromArgb(18, yarn), bx + band + 24, by + band + 84, 268, 180, 12);
                    Round(g, Color.FromArgb(48, yarn), bx + band + 47, by + band + 110, 104, 8, 4);
                    Round(g, Color.FromArgb(24, yarn), bx + band + 47, by + band + 131, 156, 7, 3);
                    g.Restore(state);
                    Text(g, (i + 1).ToString("00"), 18, Color.FromArgb(110, Ink), left, top + 337, false); Text(g, names[i], 25, Ink, left + 45, top + 330, false);
                }
                image.Save(path, ImageFormat.Png);
            }
            KnitRenderer.ClearCache();
        }
    }
}
