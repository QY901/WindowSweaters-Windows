using System;
using System.Collections.Generic;
using System.IO;

namespace WindowSweaters
{
    internal static class AppLog
    {
        private static readonly Dictionary<string, DateTime> Recent = new Dictionary<string, DateTime>();
        internal static void Write(string source, Exception error)
        {
            string key = source + ": " + error.Message;
            lock (Recent)
            {
                DateTime last;
                if (Recent.TryGetValue(key, out last) && (DateTime.UtcNow - last).TotalSeconds < 30) return;
                if (Recent.Count > 256) Recent.Clear();
                Recent[key] = DateTime.UtcNow;
                try
                {
                    Directory.CreateDirectory(Preferences.Folder);
                    string file = Path.Combine(Preferences.Folder, "errors.log");
                    if (File.Exists(file) && new FileInfo(file).Length > 512 * 1024)
                    {
                        if (File.Exists(file + ".1")) File.Delete(file + ".1");
                        File.Move(file, file + ".1");
                    }
                    File.AppendAllText(file, DateTimeOffset.Now.ToString("o") + " [" + source + "] " + error + Environment.NewLine);
                }
                catch { }
            }
        }
    }
}
