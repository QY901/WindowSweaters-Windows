using System;
using System.Drawing;

namespace WindowSweaters
{
    internal static class SeasonalThemes
    {
        // Stitch charts, not bitmap stickers: every motif uses the same yarn renderer.
        private static readonly string[] Tree = {
            "000000000", "000030000", "000111000", "000010000",
            "001211100", "011111110", "000030000", "000000000" };
        private static readonly string[] Snow = {
            "000000000", "010010010", "001010100", "000111000",
            "011111110", "001010100", "010010010", "000000000" };
        private static readonly string[] Lantern = {
            "000000000", "000333000", "003222300", "032323230",
            "032323230", "003222300", "000030000", "000000000" };
        private static readonly string[] Fret = {
            "000000000", "033333330", "030000030", "030333030",
            "030303030", "030003030", "033333030", "000000000" };
        internal static bool IsTheme(string pattern) { return pattern == "Christmas" || pattern == "Chinese"; }
        internal static Color BaseColor(string pattern)
        {
            return pattern == "Chinese" ? Color.FromArgb(155, 46, 51) : Color.FromArgb(32, 81, 65);
        }
        internal static Color[] Palette(string pattern, Color yarn, bool dim)
        {
            Color[] colors = pattern == "Chinese"
                ? new[] { yarn, Color.FromArgb(245, 231, 201), Color.FromArgb(204, 78, 56), Color.FromArgb(235, 190, 103), Color.FromArgb(75, 128, 110) }
                : new[] { yarn, Color.FromArgb(244, 235, 209), Color.FromArgb(177, 49, 63), Color.FromArgb(224, 179, 91), Color.FromArgb(82, 131, 97) };
            if (dim) for (int i = 0; i < colors.Length; i++) colors[i] = KnitRenderer.Shade(colors[i], .78f);
            return colors;
        }
        internal static int Symbol(string pattern, int col, int row)
        {
            col = (col % 24 + 24) % 24; row = (row % 8 + 8) % 8;
            if (row == 0 || row == 7)
                return pattern == "Chinese" ? (col % 6 == 0 ? 4 : 3) : (col % 6 == 0 ? 3 : 2);
            int x = col % 12 - 1;
            if (x < 0 || x >= 9) return 0;
            string[] chart = pattern == "Christmas" ? (col < 12 ? Tree : Snow) : (col < 12 ? Lantern : Fret);
            return chart[row][x] - '0';
        }
    }
}
