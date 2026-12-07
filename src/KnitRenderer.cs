using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;

namespace WindowSweaters
{
    internal static class KnitRenderer
    {
        private sealed class CachedTile { internal string Key; internal Bitmap Image; internal long Bytes; }
        private static readonly LinkedList<CachedTile> Tiles = new LinkedList<CachedTile>();
        internal const long CacheLimitBytes = 2 * 1024 * 1024;
        internal static long CacheBytes { get; private set; }
        internal static int TileBuilds, TileHits;
        internal static int CacheCount { get { return Tiles.Count; } }
        internal static void ClearCache()
        {
            foreach (CachedTile tile in Tiles) tile.Image.Dispose();
            Tiles.Clear();
            CacheBytes = 0;
        }
        private static Bitmap Cached(Color yarn, string pattern, float stitch, bool dim, out bool temporary)
        {
            temporary = false;
            string key = yarn.ToArgb() + "/" + pattern + "/" + Math.Round(stitch * 100) + "/" + dim;
            LinkedListNode<CachedTile> node = Tiles.First;
            while (node != null)
            {
                if (node.Value.Key == key)
                {
                    Bitmap result = node.Value.Image;
                    Tiles.Remove(node); Tiles.AddFirst(node); TileHits++;
                    return result;
                }
                node = node.Next;
            }
            Bitmap image = Tile(yarn, pattern, stitch, dim); TileBuilds++;
            long bytes = (long)image.Width * image.Height * 4;
            if (bytes > CacheLimitBytes) { temporary = true; return image; }
            Tiles.AddFirst(new CachedTile { Key = key, Image = image, Bytes = bytes }); CacheBytes += bytes;
            while (Tiles.Count > 48 || CacheBytes > CacheLimitBytes)
            {
                CacheBytes -= Tiles.Last.Value.Bytes; Tiles.Last.Value.Image.Dispose(); Tiles.RemoveLast();
            }
            return image;
        }
        internal static Color Shade(Color c, float light)
        {
            return Color.FromArgb(c.A, Math.Min(255, (int)(c.R * light)), Math.Min(255, (int)(c.G * light)), Math.Min(255, (int)(c.B * light)));
        }
        internal static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(Math.Min(rect.Width, rect.Height), radius * 2);
            if (d < 1) path.AddRectangle(rect);
            else
            {
                path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
            }
            return path;
        }
        private static bool Contrast(string pattern, int col, int row)
        {
            int period = pattern == "Snowflakes" ? 8 : 12;
            col = ((col % period) + period) % period;
            row = ((row % 8) + 8) % 8;
            if (pattern == "Zigzag")
            {
                int wave = col < 6 ? col : 11 - col;
                return ((row - wave + 16) % 8) < 2;
            }
            if (pattern == "Diamonds")
                return Math.Abs(col % 6 - 3) + Math.Abs(row % 8 - 4) <= 2;
            if (pattern == "Checks") return ((col / 3 + row / 2) & 1) == 0;
            if (pattern == "Stripes") return row % 8 < 2;
            if (pattern == "Hearts")
            {
                string[] heart = { "000000", "010100", "111110", "111110", "011100", "001000", "000000", "000000" };
                return heart[row][col % 6] == '1';
            }
            if (pattern == "Snowflakes")
            {
                int x = col % 8 - 4, y = row - 4;
                return (x == 0 || y == 0 || Math.Abs(x) == Math.Abs(y)) && Math.Abs(x) + Math.Abs(y) < 6;
            }
            return false;
        }
        private static Bitmap Tile(Color yarn, string pattern, float stitch, bool dim)
        {
            bool theme = SeasonalThemes.IsTheme(pattern);
            Color[] palette = theme ? SeasonalThemes.Palette(pattern, yarn, dim) : null;
            if (dim) yarn = Shade(yarn, .78f);
            int cw = Math.Max(theme ? 2 : 4, (int)Math.Round(stitch));
            int ch = theme ? cw : Math.Max(5, (int)Math.Round(stitch * 1.25f));
            int columns = theme || pattern == "Snowflakes" ? 24 : 12;
            Bitmap bitmap = new Bitmap(cw * columns, ch * 8, PixelFormat.Format32bppPArgb);
            Color contrast = yarn.GetBrightness() > .64 ? Shade(yarn, .60f) : Color.FromArgb(241, 230, 204);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Shade(yarn, .67f));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int row = -1; row <= 8; row++)
                for (int col = -1; col <= columns; col++)
                {
                    Color c = theme ? palette[SeasonalThemes.Symbol(pattern, col, row)] : Contrast(pattern, col, row) ? contrast : yarn;
                    float jitter = ((col * col * 13 + row * row * 7) % 7 - 3) * .025f;
                    float x = col * cw, y = row * ch;
                    using (SolidBrush ground = new SolidBrush(Shade(c, .72f))) g.FillRectangle(ground, x, y, cw, ch);
                    using (GraphicsPath left = new GraphicsPath())
                    using (GraphicsPath right = new GraphicsPath())
                    {
                        left.AddBezier(x + cw * .08f, y - ch * .13f, x + cw * .02f, y + ch * .31f,
                            x + cw * (.25f + jitter), y + ch * .62f, x + cw * .50f, y + ch * .88f);
                        right.AddBezier(x + cw * .92f, y - ch * .13f, x + cw * .98f, y + ch * .31f,
                            x + cw * (.75f - jitter), y + ch * .62f, x + cw * .50f, y + ch * .88f);
                        StrokeYarn(g, left, c, cw * .37f);
                        StrokeYarn(g, right, c, cw * .37f);
                    }
                }
            }
            return bitmap;
        }
        private static void StrokeYarn(Graphics g, GraphicsPath path, Color c, float width)
        {
            using (Pen shadow = new Pen(Shade(c, .48f), width + 1.5f))
            using (Pen body = new Pen(Shade(c, .89f), width))
            using (Pen light = new Pen(Shade(c, 1.17f), width * .48f))
            using (Pen fiber = new Pen(Color.FromArgb(100, Shade(c, 1.4f)), Math.Max(.45f, width * .10f)))
            {
                shadow.StartCap = shadow.EndCap = body.StartCap = body.EndCap = LineCap.Round;
                light.StartCap = light.EndCap = fiber.StartCap = fiber.EndCap = LineCap.Round;
                g.DrawPath(shadow, path);
                g.DrawPath(body, path);
                GraphicsState state = g.Save();
                g.TranslateTransform(-width * .16f, -width * .13f);
                g.DrawPath(light, path);
                g.TranslateTransform(width * .25f, 0);
                g.DrawPath(fiber, path);
                g.Restore(state);
            }
        }
        internal static string PatternFor(string pattern, string app)
        {
            if (pattern != "ByApp") return pattern;
            return new string[] { "Zigzag", "Diamonds", "Checks", "Hearts", "Snowflakes", "Stripes" }[AppColors.Hash(app) % 6];
        }
        internal static Bitmap Border(int targetWidth, int targetHeight, int band, float radius, Color yarn, string pattern, float stitch, bool dim)
        {
            return BorderPart(targetWidth, targetHeight, band, radius, yarn, pattern, stitch, dim,
                new Rectangle(0, 0, targetWidth + band * 2, targetHeight + band * 2));
        }
        internal static Rectangle[] Parts(int targetWidth, int targetHeight, int band, float radius)
        {
            int w = targetWidth + band * 2, h = targetHeight + band * 2;
            int cap = Math.Min(h / 2, band + (int)Math.Ceiling(radius) + 2);
            return new Rectangle[] {
                new Rectangle(0, 0, w, cap), new Rectangle(w - band, cap, band, h - cap * 2),
                new Rectangle(0, h - cap, w, cap), new Rectangle(0, cap, band, h - cap * 2)
            };
        }
        internal static Bitmap BorderPart(int targetWidth, int targetHeight, int band, float radius, Color yarn, string pattern, float stitch, bool dim, Rectangle viewport)
        {
            int w = targetWidth + band * 2, h = targetHeight + band * 2;
            Bitmap bitmap = new Bitmap(viewport.Width, viewport.Height, PixelFormat.Format32bppPArgb);
            Color displayYarn = dim ? Shade(yarn, .78f) : yarn;
            bool temporary = false;
            Bitmap tile = null;
            try
            {
                tile = Cached(yarn, pattern, stitch, dim, out temporary);
                using (Graphics g = Graphics.FromImage(bitmap))
                using (GraphicsPath outer = Rounded(new RectangleF(.5f, .5f, w - 1, h - 1), radius + band))
                using (GraphicsPath inner = Rounded(new RectangleF(band, band, targetWidth, targetHeight), radius))
                using (Region ring = new Region(outer))
                using (TextureBrush texture = new TextureBrush(tile, WrapMode.Tile))
                {
                    g.Clear(Color.Transparent);
                    g.TranslateTransform(-viewport.X, -viewport.Y);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    ring.Exclude(inner);
                    g.SetClip(ring, CombineMode.Replace);
                    Edge(g, texture, new PointF[] { new PointF(0, 0), new PointF(w, 0), new PointF(w - band, band + 1), new PointF(band, band + 1) }, 0, 0, 0, w, band);
                    Edge(g, texture, new PointF[] { new PointF(w, 0), new PointF(w, h), new PointF(w - band - 1, h - band), new PointF(w - band - 1, band) }, w, 0, 90, h, band);
                    Edge(g, texture, new PointF[] { new PointF(0, h), new PointF(w, h), new PointF(w - band, h - band - 1), new PointF(band, h - band - 1) }, w, h, 180, w, band);
                    Edge(g, texture, new PointF[] { new PointF(0, 0), new PointF(0, h), new PointF(band + 1, h - band), new PointF(band + 1, band) }, 0, h, 270, h, band);
                    g.ResetClip();
                    using (Pen outline = new Pen(Color.FromArgb(130, Shade(displayYarn, .52f)), 1)) g.DrawPath(outline, outer);
                    using (Pen outline = new Pen(Color.FromArgb(140, Shade(displayYarn, .56f)), 1)) g.DrawPath(outline, inner);
                }
                return bitmap;
                }
            catch { bitmap.Dispose(); throw; }
            finally { if (temporary && tile != null) tile.Dispose(); }
        }
        private static void Edge(Graphics g, TextureBrush texture, PointF[] clip, float x, float y, float angle, int length, int band)
        {
            GraphicsState state = g.Save();
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(clip);
                g.SetClip(path, CombineMode.Intersect);
            }
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);
            g.FillRectangle(texture, 0, 0, length, band + 2);
            g.Restore(state);
        }
    }
}
