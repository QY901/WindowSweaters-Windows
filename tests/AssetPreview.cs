using System;
using System.IO;

namespace WindowSweaters
{
    internal static class AssetPreview
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length != 1) return 2;
            string directory = Path.GetFullPath(args[0]);
            Directory.CreateDirectory(directory);
            ThemePreview.Write(directory);
            ThemePreview.WriteGallery(Path.Combine(directory, "patterns.png"));
            return 0;
        }
    }
}
