using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace WindowSweaters
{
    internal static class ThemePreview
    {
        internal static void Write(string directory)
        {
            using (Bitmap christmas = Card("Christmas"))
            using (Bitmap chinese = Card("Chinese"))
            using (Bitmap pair = new Bitmap(1760, 560))
            using (Graphics g = Graphics.FromImage(pair))
            {
                christmas.Save(Path.Combine(directory, "theme-christmas.png"), ImageFormat.Png);
                chinese.Save(Path.Combine(directory, "theme-chinese.png"), ImageFormat.Png);
                g.DrawImageUnscaled(christmas, 0, 0); g.DrawImageUnscaled(chinese, 880, 0);
                pair.Save(Path.Combine(directory, "themes-preview.png"), ImageFormat.Png);
            }
        }
        private static Bitmap Card(string theme)
        {
            bool christmas = theme == "Christmas";
            Bitmap image = new Bitmap(880, 560, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(image))
            using (Font heading = new Font("Microsoft YaHei UI", 23, FontStyle.Bold))
            using (Font label = new Font("Microsoft YaHei UI", 11))
            using (Font windowTitle = new Font("Microsoft YaHei UI", 22, FontStyle.Bold))
            using (SolidBrush ink = new SolidBrush(christmas ? Color.FromArgb(37, 74, 61) : Color.FromArgb(114, 44, 43)))
            using (SolidBrush muted = new SolidBrush(Color.FromArgb(124, 118, 102)))
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(christmas ? Color.FromArgb(232, 239, 229) : Color.FromArgb(246, 234, 215));
                g.DrawString(christmas ? "圣诞针织 / Christmas" : "锦绣中国 / Chinese style", heading, ink, 56, 35);
                g.DrawString(christmas ? "松绿 · 浆果红 · 暖白  /  Trees & snowflakes" : "朱红 · 鎏金 · 玉绿  /  Lanterns & fretwork", label, muted, 60, 88);
                int x = 104, y = 184, w = 672, h = 272;
                using (Bitmap border = KnitRenderer.Border(w, h, 32, 10, SeasonalThemes.BaseColor(theme), theme, 4, false))
                    g.DrawImageUnscaled(border, x - 32, y - 32);
                using (GraphicsPath panel = KnitRenderer.Rounded(new RectangleF(x, y, w, h), 10))
                using (SolidBrush paper = new SolidBrush(Color.FromArgb(255, 252, 244)))
                    g.FillPath(paper, panel);
                using (SolidBrush dot = new SolidBrush(christmas ? Color.FromArgb(177, 49, 63) : Color.FromArgb(203, 151, 67)))
                    for (int i = 0; i < 3; i++) g.FillEllipse(dot, x + 22 + i * 17, y + 20, 7, 7);
                g.DrawString(christmas ? "Merry & bright." : "灯火可亲，万事胜意。", windowTitle, ink, x + 40, y + 103);
                g.DrawString(christmas ? "圣诞树与雪花，织进冬日桌面。" : "一针一线，织出喜气与团圆。", label, muted, x + 42, y + 157);
                g.DrawString("32 px border · 4 px stitches · actual renderer preview", label, muted, 104, 514);
            }
            return image;
        }
    }
}
