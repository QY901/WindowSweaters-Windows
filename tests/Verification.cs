using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Windows.Forms;
using System.Linq;

namespace WindowSweaters
{
    internal sealed class VerificationTarget : Form
    {
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x8001)
            {
                message.Result = Native.AllowSetForegroundWindow((uint)message.WParam.ToInt32()) ? new IntPtr(1) : IntPtr.Zero;
                return;
            }
            base.WndProc(ref message);
        }
    }
    [DataContract] internal sealed class CheckResult
    {
        [DataMember] public string Name;
        [DataMember] public bool Passed;
        [DataMember] public string Detail;
    }
    [DataContract] internal sealed class VerificationReport
    {
        [DataMember] public string Timestamp;
        [DataMember] public string OS;
        [DataMember] public bool Passed;
        [DataMember] public List<CheckResult> Checks = new List<CheckResult>();
        [DataMember] public Dictionary<string, double> Measurements = new Dictionary<string, double>();
    }
    internal static class Verification
    {
        internal static string ProductExecutablePath;
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Native.POINT point);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wparam, IntPtr lparam);
        [DllImport("user32.dll")] private static extern uint GetGuiResources(IntPtr process, uint flags);
        [StructLayout(LayoutKind.Sequential)] private struct QueueMessage
        {
            internal IntPtr Window;
            internal uint Message;
            internal UIntPtr WParam;
            internal IntPtr LParam;
            internal uint Time;
            internal Native.POINT Point;
            internal uint Private;
        }
        [DllImport("user32.dll")] private static extern bool PeekMessage(out QueueMessage message, IntPtr window, uint min, uint max, uint remove);
        [DllImport("user32.dll")] private static extern bool TranslateMessage(ref QueueMessage message);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref QueueMessage message);
        // Service real HWND notifications while deliberately leaving WM_TIMER queued.
        // This catches regressions hidden by sleeping and then forcing manager.Tick().
        private static void PumpPositionEvents(int milliseconds)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < milliseconds)
            {
                QueueMessage message;
                while (PeekMessage(out message, IntPtr.Zero, 0, 0x112, 1) || PeekMessage(out message, IntPtr.Zero, 0x114, UInt32.MaxValue, 1))
                { TranslateMessage(ref message); DispatchMessage(ref message); }
                Thread.Sleep(1);
            }
        }
        private static void Pump(int milliseconds)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < milliseconds) { Application.DoEvents(); Thread.Sleep(12); }
        }
        private static void Require(bool condition, string detail) { if (!condition) throw new Exception(detail); }
        private static void Check(VerificationReport report, string name, Action action)
        {
            try { action(); report.Checks.Add(new CheckResult { Name = name, Passed = true, Detail = "OK" }); }
            catch (Exception ex) { report.Checks.Add(new CheckResult { Name = name, Passed = false, Detail = ex.Message }); }
        }
        internal static int Run(string directory)
        {
            Directory.CreateDirectory(directory);
            string originalFolder = Preferences.OverrideFolder;
            Preferences.OverrideFolder = Path.Combine(Path.GetFullPath(directory), "sandbox");
            VerificationReport report = new VerificationReport { Timestamp = DateTimeOffset.Now.ToString("o"), OS = Environment.OSVersion.ToString() };
            Process target = null;
            WindowManager manager = null;
            try
            {
                Preferences prefs = new Preferences { DimInactive = false };
                Check(report, "Runtime integrity is readable and desktop verification is unrestricted", delegate
                {
                    Require(RuntimeAccess.IntegrityLevel >= 0x2000 && !RuntimeAccess.Limited, "Run desktop verification from a normal, unrestricted desktop process.");
                    report.Measurements["IntegrityLevel"] = RuntimeAccess.IntegrityLevel;
                });
                Check(report, "Preferences round trip and validation", delegate
                {
                    string path = Path.Combine(directory, "settings-roundtrip.json");
                    Preferences original = new Preferences { Width = 29, Stitch = 7, Pattern = "Diamonds", ActiveOnly = true };
                    original.Excluded.Add("test-app"); original.Write(path);
                    Preferences loaded = Preferences.Read(path);
                    Require(loaded.Width == 29 && loaded.Stitch == 7 && loaded.ActiveOnly && loaded.Pattern == "Diamonds" && loaded.IsExcluded("TEST-APP"), "Settings did not survive serialization.");
                    loaded.Width = 999; loaded.Stitch = -5; loaded.Pattern = "invalid"; loaded.Normalize();
                    Require(loaded.Width == 40 && loaded.Stitch == 4 && loaded.Pattern == "ByApp", "Invalid settings were not clamped.");
                });
                Check(report, "Transparent center, rounded corners and knit detail", delegate
                {
                    using (Bitmap image = KnitRenderer.Border(500, 260, 26, 9, Color.FromArgb(99, 143, 119), "Zigzag", 6, false))
                    {
                        Require(image.GetPixel(250, 130).A == 0, "Center must remain transparent.");
                        Require(image.GetPixel(0, 0).A == 0, "Outside corner must be transparent.");
                        HashSet<int> colors = new HashSet<int>();
                        for (int y = 2; y < 24; y++) for (int x = 40; x < 400; x++) colors.Add(image.GetPixel(x, y).ToArgb());
                        Require(colors.Count > 100, "Knit texture has insufficient detail.");
                        image.Save(Path.Combine(directory, "border-render.png"), ImageFormat.Png);
                    }
                    DrawPreview(Path.Combine(directory, "preview.png"));
                });
                Check(report, "v0.1 settings migrate with new defaults", delegate
                {
                    string legacy = Path.Combine(directory, "legacy.json");
                    File.WriteAllText(legacy, "{\"Width\":21,\"Stitch\":5,\"Pattern\":\"Checks\",\"Excluded\":[\"Code.EXE\"]}");
                    Preferences migrated = Preferences.Read(legacy);
                    Require(migrated.Width == 21 && migrated.Pattern == "Checks" && migrated.IsExcluded("code"), "Legacy settings lost.");
                    Require(migrated.DefaultEnabled && !migrated.HideWhileResizing && migrated.HotkeyEnabled && migrated.Version == 2, "New defaults were not applied.");
                });
                Check(report, "Corrupt settings recover backup without deleting original", delegate
                {
                    Directory.CreateDirectory(Preferences.Folder);
                    new Preferences { Width = 27 }.Write(Preferences.FileName);
                    new Preferences { Width = 28 }.Write(Preferences.FileName);
                    File.WriteAllText(Preferences.FileName, "broken json");
                    Preferences recovered = Preferences.Load();
                    Require(recovered.Width == 27 && Preferences.LoadNotice != null, "Backup recovery failed.");
                    Require(Directory.GetFiles(Preferences.Folder, "*.corrupt-*").Length > 0, "Corrupt original was not preserved.");
                    recovered.Write(Preferences.FileName);
                    Require(Preferences.Read(Preferences.FileName + ".bak").Width == 27, "Saving after recovery overwrote the good backup.");
                    Preferences.LoadNotice = null;
                });
                Check(report, "Independent app rules and whitelist defaults", delegate
                {
                    Preferences defaults = new Preferences();
                    Require(defaults.DefaultEnabled && !defaults.IsExcluded("new-app"), "New windows should get borders by default.");
                    defaults.SetEnabled("manual-off", false);
                    string defaultPath = Path.Combine(directory, "sandbox", "default-enabled.json");
                    defaults.Write(defaultPath);
                    Preferences reopened = Preferences.Read(defaultPath);
                    Require(reopened.DefaultEnabled && reopened.IsExcluded("manual-off") && !reopened.IsExcluded("another-new-app"), "Manual opt-out did not survive restart or disabled other new apps.");
                    Preferences rules = new Preferences { DefaultEnabled = false };
                    Require(rules.IsExcluded("new-app"), "New apps did not start disabled.");
                    rules.SetEnabled("Code.EXE", true);
                    AppRule rule = rules.Rule("code"); rule.ColorHex = "#123456"; rule.Pattern = "Hearts"; rule.Width = 31;
                    Require(!rules.IsExcluded("code") && rules.ColorFor("code", null).ToArgb() == Color.FromArgb(18, 52, 86).ToArgb(), "Rule color or enable failed.");
                    Require(rules.WidthFor("code") == 31 && rules.PatternFor("code") == "Hearts" && rules.WidthFor("other") == 24, "Rules leaked to another app.");
                    Require(Preferences.AppKey("app.name.exe") == "app.name", "Dotted process names were corrupted.");
                });
                Check(report, "Split renderer matches full border with much smaller surfaces", delegate
                {
                    int w = 480, h = 280, band = 24;
                    Rectangle[] parts = KnitRenderer.Parts(w, h, band, 8);
                    using (Bitmap full = KnitRenderer.Border(w, h, band, 8, Color.SeaGreen, "Hearts", 6, false))
                    using (Bitmap combined = new Bitmap(full.Width, full.Height, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics g = Graphics.FromImage(combined))
                            foreach (Rectangle part in parts)
                                using (Bitmap strip = KnitRenderer.BorderPart(w, h, band, 8, Color.SeaGreen, "Hearts", 6, false, part)) g.DrawImageUnscaled(strip, part.Location);
                        int different = 0;
                        for (int y = 0; y < full.Height; y++) for (int x = 0; x < full.Width; x++)
                            if (full.GetPixel(x, y).ToArgb() != combined.GetPixel(x, y).ToArgb()) different++;
                        Require(different < full.Width * full.Height * .015, "Split border has visual gaps: " + different);
                        combined.Save(Path.Combine(directory, "split-render.png"), ImageFormat.Png);
                    }
                    Rectangle[] large = KnitRenderer.Parts(3840, 2160, 24, 8);
                    double fullBytes = (3840 + 48.0) * (2160 + 48) * 4;
                    double splitBytes = large.Sum(p => (double)p.Width * p.Height * 4);
                    report.Measurements["4KFullSurfaceBytes"] = fullBytes;
                    report.Measurements["4KSplitSurfaceBytes"] = splitBytes;
                    report.Measurements["4KSurfaceReductionPercent"] = (1 - splitBytes / fullBytes) * 100;
                    Require(splitBytes < fullBytes * .08, "Split surfaces did not reduce allocation sufficiently.");
                });
                Check(report, "Texture cache reuses tiles and stays bounded", delegate
                {
                    int before = KnitRenderer.TileBuilds;
                    for (int i = 0; i < 6; i++) using (Bitmap b = KnitRenderer.Border(300 + i, 180, 24, 8, Color.CadetBlue, "Snowflakes", 6, false)) { }
                    Require(KnitRenderer.TileBuilds <= before + 1, "Resizing rebuilt cached yarn tiles.");
                    for (int i = 0; i < 55; i++) using (Bitmap b = KnitRenderer.Border(120, 80, 12, 4, Color.FromArgb(60 + i, 110, 130), "Stripes", 5, false)) { }
                    Require(KnitRenderer.CacheCount <= 48, "Texture cache exceeded its limit.");
                });
                Check(report, "High-DPI texture churn stays within the byte budget and clears native images", delegate
                {
                    KnitRenderer.ClearCache();
                    for (int i = 0; i < 60; i++)
                        using (Bitmap b = KnitRenderer.Border(240, 160, 24, 8, Color.FromArgb(50 + i * 2, 100, 130), "Christmas", 20, false)) { }
                    Require(KnitRenderer.CacheBytes > 0 && KnitRenderer.CacheBytes <= KnitRenderer.CacheLimitBytes, "High-DPI tiles exceeded the byte budget.");
                    report.Measurements["HighDpiCacheRetainedBytes"] = KnitRenderer.CacheBytes;
                    using (Bitmap oversized = KnitRenderer.Border(120, 80, 12, 4, Color.SeaGreen, "Christmas", 80, false)) { }
                    Require(KnitRenderer.CacheBytes <= KnitRenderer.CacheLimitBytes, "Oversized tile was retained in cache.");
                    KnitRenderer.ClearCache();
                    Require(KnitRenderer.CacheCount == 0 && KnitRenderer.CacheBytes == 0, "Clearing cache retained images or byte accounting.");
                });
                Check(report, "Future or malformed imports do not mutate current settings", delegate
                {
                    string invalid = Path.Combine(directory, "invalid-import.json");
                    File.WriteAllText(invalid, "{\"Version\":999,\"Width\":40}");
                    bool rejected = false;
                    try { prefs.CopyFrom(Preferences.Read(invalid)); } catch (InvalidDataException) { rejected = true; }
                    Require(rejected && prefs.Width == 24, "Future settings were applied.");
                });
                Check(report, "All patterns render distinct yarn layouts", delegate
                {
                    HashSet<long> hashes = new HashSet<long>();
                    foreach (string pattern in Preferences.Patterns.Where(x => x != "ByApp"))
                    using (Bitmap image = KnitRenderer.Border(240, 130, 32, 8, Color.SeaGreen, pattern, 5, false))
                    {
                        long hash = 17;
                        for (int y = 2; y < 30; y += 2) for (int x = 40; x < 250; x += 3) hash = unchecked(hash * 31 + image.GetPixel(x, y).ToArgb());
                        Require(hashes.Add(hash), "Duplicate output for " + pattern);
                        image.Save(Path.Combine(directory, "pattern-" + pattern + ".png"), ImageFormat.Png);
                    }
                    DrawGallery(Path.Combine(directory, "patterns.png"));
                });
                Check(report, "Seasonal patterns preserve dimensions, language and app overrides through configuration round trips", delegate
                {
                    Preferences themed = new Preferences { Language = "en", DefaultEnabled = false, ActiveOnly = true };
                    AppRule custom = themed.Rule("custom", true); custom.ColorHex = "#123456"; custom.Pattern = "Hearts"; custom.Width = 17; custom.Enabled = true;
                    foreach (string theme in new[] { "Christmas", "Chinese" })
                    {
                        themed.Pattern = theme;
                        Require(themed.Width == 24 && themed.Stitch == 6 && themed.DimInactive, "Pattern selection changed independent appearance preferences.");
                        Require(themed.Language == "en" && themed.ActiveOnly && !themed.DefaultEnabled, "Theme changed unrelated preferences.");
                        Require(themed.PatternFor("custom") == "Hearts" && themed.WidthFor("custom") == 17 && !themed.IsExcluded("custom"), "Theme overwrote app rules.");
                        Require(themed.ColorFor("custom", null).ToArgb() == Color.FromArgb(18, 52, 86).ToArgb(), "Theme overwrote custom app color.");
                        Require(themed.ColorFor("plain-app", null).ToArgb() == SeasonalThemes.BaseColor(theme).ToArgb(), "Missing default theme palette.");
                        string file = Path.Combine(directory, "sandbox", "theme-" + theme + ".json"); themed.Write(file);
                        Preferences loaded = Preferences.Read(file);
                        Require(loaded.Pattern == theme && loaded.Language == "en" && loaded.Rules.Count == 1, "Theme or language did not round trip.");
                    }
                });
                Check(report, "Legacy language default and unsupported locale fallback remain compatible", delegate
                {
                    string file = Path.Combine(directory, "sandbox", "language-legacy.json");
                    File.WriteAllText(file, "{\"Version\":2,\"Pattern\":\"Snowflakes\"}");
                    Require(Preferences.Read(file).Language == "zh-CN", "Legacy configuration lost the Simplified Chinese default.");
                    File.WriteAllText(file, "{\"Version\":2,\"Language\":\"invalid\",\"Pattern\":\"Chinese\"}");
                    Preferences loaded = Preferences.Read(file);
                    Require(loaded.Language == "zh-CN" && loaded.Pattern == "Chinese", "Unsupported language fallback changed the pattern.");
                });
                Check(report, "Theme renderer keeps transparent centers, split surfaces and dimmed accent colors at multiple scales", delegate
                {
                    foreach (string theme in new[] { "Christmas", "Chinese" })
                    foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
                    {
                        int w = (int)(320 * scale), h = (int)(160 * scale), band = (int)(32 * scale);
                        Color yarn = SeasonalThemes.BaseColor(theme);
                        using (Bitmap full = KnitRenderer.Border(w, h, band, 8 * scale, yarn, theme, 4 * scale, false))
                        using (Bitmap dark = KnitRenderer.Border(w, h, band, 8 * scale, yarn, theme, 4 * scale, true))
                        using (Bitmap combined = new Bitmap(full.Width, full.Height, PixelFormat.Format32bppPArgb))
                        {
                            Require(full.GetPixel(full.Width / 2, full.Height / 2).A == 0 && full.GetPixel(0, 0).A == 0, "Theme fills transparent areas.");
                            using (Graphics g = Graphics.FromImage(combined))
                                foreach (Rectangle part in KnitRenderer.Parts(w, h, band, 8 * scale))
                                    using (Bitmap strip = KnitRenderer.BorderPart(w, h, band, 8 * scale, yarn, theme, 4 * scale, false, part)) g.DrawImageUnscaled(strip, part.Location);
                            int different = 0, sampled = 0;
                            for (int y = 0; y < full.Height; y += 2) for (int x = 0; x < full.Width; x += 2)
                            {
                                sampled++;
                                if (full.GetPixel(x, y).ToArgb() != combined.GetPixel(x, y).ToArgb()) different++;
                            }
                            Require(different < sampled * .015, "Split theme has seams: " + theme + " scale " + scale);
                            for (int y = 2; y < band - 2; y += 3) for (int x = band + 8; x < full.Width - band - 8; x += 3)
                            {
                                Color a = full.GetPixel(x, y), b = dark.GetPixel(x, y);
                                Require(b.R <= a.R + 2 && b.G <= a.G + 2 && b.B <= a.B + 2, "Theme accent remained bright while dimmed.");
                            }
                        }
                    }
                    ThemePreview.Write(directory);
                });
                target = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--test-window " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
                Stopwatch startup = Stopwatch.StartNew();
                IntPtr hwnd = IntPtr.Zero;
                while (startup.ElapsedMilliseconds < 8000)
                {
                    Pump(100); target.Refresh(); hwnd = target.MainWindowHandle;
                    if (hwnd != IntPtr.Zero) break;
                }
                Require(hwnd != IntPtr.Zero, "Verification target did not start.");
                Check(report, "Tracking an app with decoration disabled creates no layered windows", delegate
                {
                    using (WindowManager disabled = new WindowManager(new Preferences { DefaultEnabled = false }, target.Id))
                    {
                        disabled.RefreshWindows();
                        Require(disabled.Borders.ContainsKey(hwnd), "Disabled app disappeared from discovery.");
                        Require(disabled.Borders[hwnd].SurfaceCount == 0 && disabled.SurfaceBytes == 0, "Disabled discovery allocated border surfaces.");
                    }
                });
                Check(report, "Opening the panel immediately discovers desktop windows before timer ticks", delegate
                {
                    using (WindowManager desktop = new WindowManager(new Preferences { DefaultEnabled = false, HotkeyEnabled = false }))
                    using (SettingsForm panel = new SettingsForm(desktop, delegate { }))
                    {
                        panel.Show();
                        Require(desktop.ScanCount > 0 && desktop.Borders.ContainsKey(hwnd), "Initial panel showed an empty list until a later timer tick.");
                        Require(desktop.EnumeratedWindows >= desktop.EligibleWindows && desktop.EligibleWindows > 0 && desktop.LastDiscoverError == null, "Desktop enumeration failed.");
                        report.Measurements["DesktopWindowsDiscovered"] = desktop.Borders.Count;
                    }
                });
                Check(report, "Rescan button rediscovers a newly shown window without waiting for timer ticks", delegate
                {
                    using (WindowManager desktop = new WindowManager(new Preferences { DefaultEnabled = false, HotkeyEnabled = false }))
                    using (SettingsForm panel = new SettingsForm(desktop, delegate { }))
                    {
                        panel.Show(); panel.SelectedTab = 1;
                        Native.ShowWindow(hwnd, 0); desktop.RefreshWindows();
                        Require(!desktop.Borders.ContainsKey(hwnd), "Hidden target stayed eligible.");
                        int scans = desktop.ScanCount;
                        Native.ShowWindow(hwnd, 4);
                        Descendants(panel).OfType<Button>().Single(x => x.Text == L.T("重新识别")).PerformClick();
                        Require(desktop.ScanCount > scans && desktop.Borders.ContainsKey(hwnd), "Rescan did not discover the target synchronously.");
                        Require(Descendants(panel).OfType<CheckedListBox>().Single().Items.Cast<string>().Contains(desktop.Borders[hwnd].AppName), "Rescan left the application list stale.");
                    }
                });
                manager = new WindowManager(prefs, target.Id);
                Pump(500); manager.Tick();
                Require(manager.Borders.ContainsKey(hwnd), "Target was not discovered.");
                Overlay overlay = manager.Borders[hwnd];
                Check(report, "Native overlay visible with DPI-scaled frame alignment", delegate
                {
                    Require(Native.IsWindowVisible(overlay.Handle), "Overlay is hidden.");
                    AssertAligned(hwnd, overlay, prefs.Width);
                });
                Check(report, "Click-through and no-activation flags", delegate
                {
                    int required = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
                    foreach (IntPtr handle in overlay.Handles)
                    {
                        Require((Native.GetWindowLong(handle, Native.GWL_EXSTYLE) & required) == required, "Missing overlay window flags.");
                        Require(SendMessage(handle, Native.WM_NCHITTEST, IntPtr.Zero, IntPtr.Zero).ToInt32() == Native.HTTRANSPARENT, "Hit test did not pass through.");
                    }
                    Native.RECT frame = Native.Frame(hwnd);
                    IntPtr hit = WindowFromPoint(new Native.POINT(frame.Left - (int)(prefs.Width * Native.Scale(hwnd) / 2), frame.Top + frame.Height / 2));
                    Require(!overlay.Handles.Contains(hit), "Overlay intercepted pointer hit testing.");
                });
                Check(report, "Border stays immediately behind its target", delegate
                {
                    Require(Native.GetWindow(overlay.Handle, 3) == hwnd, "Overlay has incorrect stacking order.");
                    IntPtr[] handles = overlay.Handles;
                    for (int i = 1; i < handles.Length; i++) Require(Native.GetWindow(handles[i], 3) == handles[i - 1], "Strip stacking order broke.");
                });
                Check(report, "Move tracking reuses rendered texture", delegate
                {
                    int renders = overlay.RenderCount;
                    Native.RECT before;
                    Native.GetWindowRect(hwnd, out before);
                    Native.SetWindowPos(hwnd, IntPtr.Zero, before.Left + 43, before.Top + 31, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                    Pump(200); manager.Tick();
                    AssertAligned(hwnd, overlay, prefs.Width);
                    Require(overlay.RenderCount == renders, "Moving needlessly rerendered the texture.");
                });
                Check(report, "Resize updates overlay dimensions", delegate
                {
                    Native.RECT before; Native.GetWindowRect(hwnd, out before);
                    Native.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, before.Width + 65, before.Height + 40, Native.SWP_NOMOVE | Native.SWP_NOACTIVATE);
                    Pump(450); manager.Tick(); AssertAligned(hwnd, overlay, prefs.Width);
                });
                Check(report, "Continuous location events align every strip without waiting for timers in all performance modes", delegate
                {
                    Native.RECT origin; Native.GetWindowRect(hwnd, out origin);
                    Native.RECT frame = Native.Frame(hwnd);
                    int renders = overlay.RenderCount;
                    string performance = prefs.Performance;
                    int samples = 0;
                    try
                    {
                        foreach (string mode in new[] { "Balanced", "Smooth", "Eco" })
                        {
                            prefs.Performance = mode; manager.Changed();
                            for (int i = 0; i < 24; i++)
                            {
                                int dx = i < 12 ? (i + 1) * 13 : (24 - i) * 13;
                                int dy = (i % 7) * 9;
                                Require(Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left + dx, origin.Top + dy, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE), "Move failed.");
                                PumpPositionEvents(12);
                                Rectangle expected = Rectangle.FromLTRB(frame.Left + dx, frame.Top + dy, frame.Right + dx, frame.Bottom + dy);
                                AssertStrips(hwnd, overlay, expected, prefs.Width, mode + " sample " + i);
                                samples++;
                            }
                        }
                        Require(overlay.RenderCount == renders, "Continuous movement rebuilt textures.");
                        report.Measurements["DragEventOnlyAlignedSamples"] = samples;
                    }
                    finally
                    {
                        prefs.Performance = performance;
                        Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left, origin.Top, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                        Pump(180); manager.Changed();
                    }
                });
                Check(report, "Resize movement conceals stale strips and restores alignment after settling", delegate
                {
                    Native.RECT origin; Native.GetWindowRect(hwnd, out origin);
                    bool prior = prefs.HideWhileResizing; prefs.HideWhileResizing = true;
                    try
                    {
                        for (int i = 1; i <= 16; i++)
                        {
                            Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left - i * 3, origin.Top + i * 2, origin.Width + i * 5, origin.Height + i * 3, Native.SWP_NOACTIVATE);
                            PumpPositionEvents(8);
                            Require(overlay.Handles.All(h => !Native.IsWindowVisible(h)), "A stale strip remained visible while resizing.");
                        }
                        Pump(400);
                        AssertAligned(hwnd, overlay, prefs.Width);
                        Require(overlay.Handles.All(Native.IsWindowVisible), "Strips did not return after resize settled.");
                    }
                    finally
                    {
                        prefs.HideWhileResizing = prior;
                        Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left, origin.Top, origin.Width, origin.Height, Native.SWP_NOACTIVATE);
                        Pump(400);
                    }
                });
                Check(report, "Live drag resize keeps every strip visible and settles to the new frame", delegate
                {
                    Native.RECT origin; Native.GetWindowRect(hwnd, out origin);
                    bool prior = prefs.HideWhileResizing; prefs.HideWhileResizing = false; manager.Changed();
                    int renders = overlay.RenderCount;
                    try
                    {
                        for (int i = 1; i <= 24; i++)
                        {
                            Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left + i, origin.Top + i, origin.Width + i * 3, origin.Height + i * 2, Native.SWP_NOACTIVATE);
                            Pump(12);
                            Require(overlay.Handles.All(Native.IsWindowVisible), "A live-resize strip disappeared.");
                        }
                        Pump(180); manager.Tick(); AssertAligned(hwnd, overlay, prefs.Width);
                        Require(overlay.RenderCount > renders, "Live resize did not refresh its texture.");
                        report.Measurements["VisibleLiveResizeSamples"] = 24;
                    }
                    finally
                    {
                        prefs.HideWhileResizing = prior;
                        Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left, origin.Top, origin.Width, origin.Height, Native.SWP_NOACTIVATE);
                        Pump(400); manager.Tick();
                    }
                });
                Check(report, "Location notifications respect pause and exclusions without timer intervention", delegate
                {
                    Native.RECT origin; Native.GetWindowRect(hwnd, out origin);
                    try
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            manager.Paused = i == 0;
                            if (i == 1) prefs.Excluded.Add(overlay.AppName);
                            manager.Changed();
                            Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left + 22 + i * 13, origin.Top + 17, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                            PumpPositionEvents(20);
                            Require(overlay.Handles.All(h => !Native.IsWindowVisible(h)), "Movement bypassed pause or app exclusion.");
                        }
                    }
                    finally
                    {
                        manager.Paused = false; prefs.Excluded.Remove(overlay.AppName);
                        Native.SetWindowPos(hwnd, IntPtr.Zero, origin.Left, origin.Top, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                        Pump(160); manager.Changed();
                    }
                });
                Check(report, "Stable desktop backs off without rerender or repeated scans", delegate
                {
                    Pump(650);
                    int renders = overlay.RenderCount, scans = manager.ScanCount, follows = manager.FollowCount;
                    TimeSpan cpu = Process.GetCurrentProcess().TotalProcessorTime;
                    Pump(1600);
                    double used = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds;
                    report.Measurements["Idle1600msCpuMilliseconds"] = used;
                    report.Measurements["Idle1600msFollows"] = manager.FollowCount - follows;
                    Require(overlay.RenderCount == renders, "Idle desktop redrew borders.");
                    Require(manager.ScanCount - scans <= 1, "Idle desktop enumerated too frequently.");
                    Require(manager.TimerInterval == 250, "Idle timer did not back off.");
                });
                Check(report, "Live app overrides resize only the selected app", delegate
                {
                    prefs.Rule(overlay.AppName, true).Width = 32; prefs.Rule(overlay.AppName).Pattern = "Snowflakes";
                    prefs.Rule(overlay.AppName).ColorHex = "#A26279"; manager.Changed();
                    AssertAligned(hwnd, overlay, 32);
                    int renders = overlay.RenderCount;
                    prefs.Rule("unrelated-app", true).Width = 39; manager.Changed();
                    Require(overlay.RenderCount == renders, "Unrelated rule invalidated the target texture.");
                    prefs.Rules.Clear(); manager.Changed();
                });
                Check(report, "Partly offscreen windows track negative desktop coordinates", delegate
                {
                    Native.RECT before; Native.GetWindowRect(hwnd, out before);
                    Native.SetWindowPos(hwnd, IntPtr.Zero, -35, 105, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                    Pump(180); manager.Tick(); AssertAligned(hwnd, overlay, prefs.Width);
                    Native.SetWindowPos(hwnd, IntPtr.Zero, before.Left, before.Top, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                    Pump(180); manager.Tick();
                });
                Check(report, "Minimize hides and restore reshow borders", delegate
                {
                    IntPtr[] oldHandles = overlay.Handles;
                    Native.ShowWindow(hwnd, 6); Pump(450); manager.Tick();
                    Require(!Native.IsWindowVisible(overlay.Handle), "Border remained after minimize.");
                    Require(overlay.SurfaceBytes == 0 && overlay.SurfaceCount == 0 && oldHandles.All(h => !Native.IsWindow(h)), "Minimized window retained layered resources.");
                    Native.ShowWindow(hwnd, 9); Pump(500); manager.Tick();
                    Require(Native.IsWindowVisible(overlay.Handle), "Border did not return after restore.");
                });
                Check(report, "Maximize hides and restore reshow borders", delegate
                {
                    Native.ShowWindow(hwnd, 3); Pump(450); manager.Tick();
                    Require(!Native.IsWindowVisible(overlay.Handle), "Border remained after maximize.");
                    Require(overlay.SurfaceBytes == 0 && overlay.SurfaceCount == 0, "Maximized window retained layered resources.");
                    Native.ShowWindow(hwnd, 9); Pump(500); manager.Tick();
                    Require(Native.IsWindowVisible(overlay.Handle), "Border did not return after unmaximize.");
                });
                Check(report, "Per-application exclusion, pause and resume", delegate
                {
                    prefs.Excluded.Add(overlay.AppName); manager.Changed();
                    Require(!Native.IsWindowVisible(overlay.Handle), "Excluded app is still decorated.");
                    Require(overlay.SurfaceCount == 0 && overlay.SurfaceBytes == 0, "Excluded app retained its bitmaps.");
                    prefs.Excluded.Clear(); manager.Changed();
                    Require(Native.IsWindowVisible(overlay.Handle), "Unexcluded app did not return.");
                    manager.Paused = true; manager.Tick();
                    Require(!Native.IsWindowVisible(overlay.Handle), "Pause did not hide the border.");
                    Require(overlay.SurfaceCount == 0 && overlay.SurfaceBytes == 0, "Paused app retained its bitmaps.");
                    manager.Paused = false; manager.Tick();
                    Require(Native.IsWindowVisible(overlay.Handle), "Resume did not restore the border.");
                });
                Check(report, "Repeated release and restore cycles keep USER objects bounded", delegate
                {
                    uint before = GetGuiResources(Process.GetCurrentProcess().Handle, 1);
                    for (int i = 0; i < 12; i++)
                    {
                        IntPtr[] old = overlay.Handles;
                        manager.Paused = true; manager.Tick();
                        Require(old.All(h => !Native.IsWindow(h)) && overlay.SurfaceCount == 0, "Released HWND survived.");
                        manager.Paused = false; manager.Tick(); AssertAligned(hwnd, overlay, prefs.Width);
                    }
                    Require(GetGuiResources(Process.GetCurrentProcess().Handle, 1) <= before + 4, "USER objects leaked across release cycles.");
                });
                Check(report, "Current-window filter hides background targets", delegate
                {
                    prefs.ActiveOnly = true;
                    using (Form focus = new Form { Text = "Temporary foreground probe", Size = new Size(250, 150), StartPosition = FormStartPosition.Manual, Location = new Point(770, 180) })
                    {
                        SendMessage(hwnd, 0x8001, new IntPtr(Process.GetCurrentProcess().Id), IntPtr.Zero);
                        focus.Show(); focus.Activate(); Native.SetForegroundWindow(focus.Handle); Pump(200); manager.Tick();
                        Require(Native.GetForegroundWindow() == focus.Handle, "Could not establish foreground for verification; current: " + Native.Title(Native.GetForegroundWindow()) + "; visible probe: " + Native.IsWindowVisible(focus.Handle));
                        Require(!Native.IsWindowVisible(overlay.Handle), "Background target remained visible in active-only mode.");
                    }
                    prefs.ActiveOnly = false; manager.Changed();
                });
                Check(report, "Repeated redraws release native GDI objects", delegate
                {
                    uint baseline = GetGuiResources(Process.GetCurrentProcess().Handle, 0);
                    for (int i = 0; i < 16; i++) { prefs.Pattern = i % 2 == 0 ? "Checks" : "Zigzag"; manager.Changed(); }
                    uint after = GetGuiResources(Process.GetCurrentProcess().Handle, 0);
                    Require(after <= baseline + 4, "GDI object growth: " + baseline + " -> " + after);
                    Require(manager.FailureCount == 0, "Native rendering raised errors.");
                });
                Check(report, "Settings panel renders", delegate
                {
                    using (SettingsForm form = new SettingsForm(manager, delegate { }))
                    {
                        form.Show(); Pump(200);
                        for (int tab = 0; tab < 3; tab++)
                        {
                            form.SelectedTab = tab; Pump(80);
                            using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
                            {
                            form.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                            bitmap.Save(Path.Combine(directory, tab == 0 ? "settings-panel.png" : "settings-tab-" + tab + ".png"), ImageFormat.Png);
                            HashSet<int> colors = new HashSet<int>();
                            for (int y = 100; y < Math.Min(280, bitmap.Height); y += 2)
                            for (int x = 45; x < Math.Min(700, bitmap.Width); x += 2) colors.Add(bitmap.GetPixel(x, y).ToArgb());
                            Require(colors.Count > 150, "Settings controls or preview did not render.");
                            }
                        }
                        form.Hide();
                    }
                });
                Check(report, "Live language and pattern selectors preserve dimensions and rules without a separate theme selector", delegate
                {
                    Preferences original = new Preferences(); original.CopyFrom(prefs);
                    try
                    {
                        using (SettingsForm form = new SettingsForm(manager, delegate { }))
                        {
                            form.Show(); Pump(120);
                            ComboBox selector = Descendants(form).OfType<ComboBox>().Single(x => x.AccessibleName == "Language");
                            selector.SelectedIndex = 1; Pump(100);
                            Require(prefs.Language == "en" && form.Text == "Window Sweaters · Knitted window borders", "Language selection did not update the live form.");
                            Require(Preferences.PatternNames.Contains("Christmas") && Preferences.PatternNames.Contains("Chinese style"), "Theme names were not translated.");
                            foreach (Control control in Descendants(form))
                                if (!(control is ComboBox) && control.Text != "语言 / Language")
                                    Require(!System.Text.RegularExpressions.Regex.IsMatch(control.Text, "[\\u4e00-\\u9fff]"), "Untranslated control: " + control.Text);
                            Require(!Descendants(form).Any(x => x.Text == "Theme" || x is Button && (x.Text == "Christmas" || x.Text == "Chinese style")), "Separate theme selector is still present.");
                            Require(Descendants(form).OfType<TextBox>().Any(x => x.AccessibleName == "Search app process names"), "Search accessibility name did not translate.");
                            ComboBox patterns = Descendants(form).OfType<ComboBox>().Single(x => x.Name == "GlobalPattern");
                            int originalWidth = prefs.Width, originalStitch = prefs.Stitch;
                            patterns.SelectedIndex = Array.IndexOf(Preferences.Patterns, "Christmas");
                            Require(prefs.Pattern == "Christmas" && prefs.Language == "en" && prefs.Width == originalWidth && prefs.Stitch == originalStitch, "English pattern selection changed dimensions.");
                            for (int tab = 0; tab < 3; tab++)
                            {
                                form.SelectedTab = tab; Pump(50);
                                using (Bitmap snapshot = new Bitmap(form.Width, form.Height))
                                { form.DrawToBitmap(snapshot, new Rectangle(Point.Empty, snapshot.Size)); snapshot.Save(Path.Combine(directory, "settings-en-" + tab + ".png"), ImageFormat.Png); }
                            }
                            form.SelectedTab = 0; selector.SelectedIndex = 0; Pump(70);
                            Require(prefs.Language == "zh-CN" && form.Text == "Window Sweaters · 给窗口穿件毛衣", "Switching back to Simplified Chinese failed.");
                            patterns.SelectedIndex = Array.IndexOf(Preferences.Patterns, "Chinese");
                            Require(prefs.Pattern == "Chinese" && prefs.Language == "zh-CN", "Chinese pattern selection did not work.");
                            using (Bitmap snapshot = new Bitmap(form.Width, form.Height))
                            { form.DrawToBitmap(snapshot, new Rectangle(Point.Empty, snapshot.Size)); snapshot.Save(Path.Combine(directory, "settings-zh-themes.png"), ImageFormat.Png); }
                        }
                    }
                    finally { prefs.CopyFrom(original); manager.Changed(); }
                });
                Check(report, "Unsaved app edits survive process-list refresh and language changes until explicitly applied", delegate
                {
                    Preferences original = new Preferences(); original.CopyFrom(prefs);
                    try
                    {
                        prefs.Language = "zh-CN"; prefs.Rule("draft-app", true).ColorHex = "#123456"; manager.Changed();
                        using (SettingsForm form = new SettingsForm(manager, delegate { }))
                        {
                            form.Show(); form.SelectedTab = 1; Pump(80);
                            CheckedListBox list = Descendants(form).OfType<CheckedListBox>().Single();
                            list.SelectedItem = "draft-app";
                            TextBox color = Descendants(form).OfType<TextBox>().Single(x => x.Name == "AppColor");
                            ComboBox appPattern = Descendants(form).OfType<ComboBox>().Single(x => x.Name == "AppPattern");
                            NumericUpDown appWidth = Descendants(form).OfType<NumericUpDown>().Single();
                            color.Text = "#ABCDEF"; appPattern.SelectedIndex = Array.IndexOf(Preferences.Patterns, "Hearts") + 1; appWidth.Value = 31;
                            prefs.Rule("newly-discovered-app", true); Pump(1150);
                            Descendants(form).OfType<Button>().Single(x => x.Text == L.T("重新识别")).PerformClick();
                            Require(color.Text == "#ABCDEF" && appPattern.SelectedIndex == Array.IndexOf(Preferences.Patterns, "Hearts") + 1 && appWidth.Value == 31, "A process-list refresh discarded the app draft.");
                            ComboBox language = Descendants(form).OfType<ComboBox>().Single(x => x.AccessibleName == "Language");
                            language.SelectedIndex = 1; Pump(80);
                            Require(color.Text == "#ABCDEF" && appWidth.Value == 31 && appPattern.Text == "Hearts", "Language change discarded or misinterpreted the draft.");
                            Require(Descendants(form).OfType<Label>().Single(x => x.Name == "AppTitle").Text == "draft-app", "Language change lost the selected application title.");
                            Require(color.AccessibleName == "App color #RRGGBB" && prefs.Rule("draft-app").ColorHex == "#123456", "Draft was prematurely saved or accessibility name was not translated.");
                            Descendants(form).OfType<Button>().Single(x => x.Text == "Apply rule").PerformClick();
                            AppRule saved = prefs.Rule("draft-app");
                            Require(saved.ColorHex == "#ABCDEF" && saved.Pattern == "Hearts" && saved.Width == 31, "Apply did not commit the preserved draft.");
                            color.Clear();
                            Label chip = Descendants(form).OfType<Label>().Single(x => x.Name == "ColorChip");
                            Require(chip.BackColor.ToArgb() == prefs.AutomaticColorFor("draft-app", null).ToArgb(), "Clearing custom color left a stale color chip.");
                        }
                    }
                    finally { prefs.CopyFrom(original); manager.Changed(); }
                });
                Check(report, "Narrow bilingual settings keep sliders and actions inside their scrollable viewport", delegate
                {
                    Preferences original = new Preferences(); original.CopyFrom(prefs);
                    try
                    {
                        using (SettingsForm form = new SettingsForm(manager, delegate { }))
                        {
                            form.Show(); form.Size = form.MinimumSize;
                            ComboBox language = Descendants(form).OfType<ComboBox>().Single(x => x.AccessibleName == "Language");
                            foreach (int locale in new[] { 1, 0 })
                            {
                                language.SelectedIndex = locale;
                                for (int tab = 0; tab < 3; tab++)
                                {
                                    form.SelectedTab = tab; Pump(60);
                                    foreach (Control control in Descendants(form))
                                        if (control.Visible && (control is TrackBar || control is Button) && control.Parent is FlowLayoutPanel)
                                            Require(control.Right <= control.Parent.ClientSize.Width, "Clipped action: " + control.Text);
                                    foreach (Button button in Descendants(form).OfType<Button>())
                                        if (button.Visible && button.Parent is TableLayoutPanel)
                                            Require(button.Right <= button.Parent.ClientSize.Width, "Clipped table action: " + button.Text);
                                    foreach (TrackBar slider in Descendants(form).OfType<TrackBar>())
                                        Require(slider.Right <= slider.Parent.ClientSize.Width && slider.Height >= 20 && slider.Parent.Parent.Height >= 20, "Slider is clipped or collapsed.");
                                    foreach (ComboBox combo in Descendants(form).OfType<ComboBox>())
                                        Require(combo.Height >= form.Font.Height && combo.Parent.Height >= combo.Height, "A selector row collapsed.");
                                    if (tab == 1)
                                    {
                                        CheckedListBox list = Descendants(form).OfType<CheckedListBox>().Single();
                                        Require(list.Height >= list.ItemHeight * 3, "Application list has fewer than three visible rows.");
                                    }
                                    using (Bitmap snapshot = new Bitmap(form.Width, form.Height))
                                    { form.DrawToBitmap(snapshot, new Rectangle(Point.Empty, snapshot.Size)); snapshot.Save(Path.Combine(directory, "settings-narrow-" + locale + "-" + tab + ".png"), ImageFormat.Png); }
                                }
                            }
                        }
                    }
                    finally { prefs.CopyFrom(original); manager.Changed(); }
                });
                Check(report, "Closed target disposes its border", delegate
                {
                    IntPtr[] oldHandles = overlay.Handles;
                    SendMessage(hwnd, 0x10, IntPtr.Zero, IntPtr.Zero);
                    Require(target.WaitForExit(3000), "Verification target did not exit after closing its known window.");
                    Pump(900); manager.Tick();
                    Require(!manager.Borders.ContainsKey(hwnd), "Closed target retained an overlay.");
                    Require(oldHandles.All(h => !Native.IsWindow(h)), "Native overlay was not destroyed.");
                });
                Check(report, "Single instance, reopening, close-to-tray, remote pause and clean exit", delegate { VerifyLifecycle(directory); });
                File.WriteAllText(Path.Combine(directory, "diagnostics.txt"), Diagnostics.Describe(manager, "Verification profile; hotkey not registered"));
            }
            catch (Exception ex) { report.Checks.Add(new CheckResult { Name = "Verification execution", Passed = false, Detail = ex.ToString() }); }
            finally
            {
                if (manager != null) manager.Dispose();
                Preferences.OverrideFolder = originalFolder;
                KnitRenderer.ClearCache();
                if (target != null)
                {
                    try { if (!target.HasExited) { target.CloseMainWindow(); if (!target.WaitForExit(1000)) target.Kill(); } } catch { }
                    target.Dispose();
                }
            }
            report.Passed = report.Checks.Count >= 25 && report.Checks.TrueForAll(x => x.Passed);
            using (FileStream file = File.Create(Path.Combine(directory, "results.json")))
                new DataContractJsonSerializer(typeof(VerificationReport)).WriteObject(file, report);
            return report.Passed ? 0 : 1;
        }
        private static void AssertAligned(IntPtr target, Overlay border, int width)
        {
            Native.RECT t = Native.Frame(target);
            Rectangle b = border.Bounds;
            int band = (int)Math.Round(width * Native.Scale(target));
            Require(b.Left == t.Left - band && b.Top == t.Top - band && b.Width == t.Width + 2 * band && b.Height == t.Height + 2 * band,
                "Expected " + (t.Left - band) + "," + (t.Top - band) + " " + (t.Width + 2 * band) + "x" + (t.Height + 2 * band) + "; got " + b.Left + "," + b.Top + " " + b.Width + "x" + b.Height);
        }
        private static IEnumerable<Control> Descendants(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (Control nested in Descendants(child)) yield return nested;
            }
        }
        private static void AssertStrips(IntPtr target, Overlay border, Rectangle frame, int width, string sample)
        {
            int band = (int)Math.Round(width * Native.Scale(target));
            int preference;
            float radius = Native.DwmGetWindowAttribute(target, 33, out preference, 4) == 0 && preference != 1
                ? (preference == 3 ? 4 : 8) * Native.Scale(target) : 0;
            Rectangle[] parts = KnitRenderer.Parts(frame.Width, frame.Height, band, radius);
            IntPtr[] handles = border.Handles;
            for (int i = 0; i < handles.Length; i++)
            {
                Native.RECT actual; Native.GetWindowRect(handles[i], out actual);
                Rectangle expected = parts[i]; expected.Offset(frame.Left - band, frame.Top - band);
                Require(Native.IsWindowVisible(handles[i]), sample + ": strip " + i + " is hidden.");
                Require(actual.Left == expected.Left && actual.Top == expected.Top && actual.Width == expected.Width && actual.Height == expected.Height,
                    sample + ": strip " + i + " detached; expected " + expected + ", actual " + Rectangle.FromLTRB(actual.Left, actual.Top, actual.Right, actual.Bottom));
                Require(Native.GetWindow(handles[i], 3) == (i == 0 ? target : handles[i - 1]), sample + ": strip stacking changed.");
            }
        }
        private static void VerifyLifecycle(string directory)
        {
            string profile = Path.GetFullPath(Path.Combine(directory, "sandbox", "lifecycle"));
            Directory.CreateDirectory(profile);
            new Preferences { DefaultEnabled = false, HotkeyEnabled = false, Language = "en" }.Write(Path.Combine(profile, "settings.json"));
            string args = "--data-dir \"" + profile + "\"";
            string title = "WindowSweaters.Control." + AppColors.Hash(profile.ToLowerInvariant()).ToString("x8");
            Process child = null;
            IntPtr control = IntPtr.Zero;
            try
            {
                child = Process.Start(new ProcessStartInfo(ProductExecutablePath, args + " --background") { UseShellExecute = false });
                Stopwatch watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 6000 && control == IntPtr.Zero) { Pump(80); control = ControlWindow.FindWindow(null, title); }
                Require(control != IntPtr.Zero, "Background service did not create its control window.");
                Require(SendMessage(control, ControlWindow.StatusMessage, IntPtr.Zero, IntPtr.Zero).ToInt32() == 0, "Background start displayed a panel.");
                using (Process second = Process.Start(new ProcessStartInfo(ProductExecutablePath, args) { UseShellExecute = false }))
                {
                    Require(second.WaitForExit(6000) && second.ExitCode == 0, "Second instance did not hand off.");
                }
                Pump(200);
                Require((SendMessage(control, ControlWindow.StatusMessage, IntPtr.Zero, IntPtr.Zero).ToInt32() & 2) != 0, "Second launch failed to open the panel.");
                IntPtr panel = IntPtr.Zero;
                Native.EnumWindows(delegate(IntPtr hwnd, IntPtr ignored)
                {
                    uint pid; Native.GetWindowThreadProcessId(hwnd, out pid);
                    if (pid == child.Id && Native.Title(hwnd) == "Window Sweaters · Knitted window borders") panel = hwnd;
                    return true;
                }, IntPtr.Zero);
                Require(panel != IntPtr.Zero, "Settings panel not found.");
                SendMessage(panel, 0x10, IntPtr.Zero, IntPtr.Zero); Pump(150);
                Require(!child.HasExited && (SendMessage(control, ControlWindow.StatusMessage, IntPtr.Zero, IntPtr.Zero).ToInt32() & 2) == 0, "Closing the panel stopped the service.");
                using (Process pause = Process.Start(new ProcessStartInfo(ProductExecutablePath, args + " --pause") { UseShellExecute = false })) Require(pause.WaitForExit(4000) && pause.ExitCode == 0, "Pause command failed.");
                Pump(100);
                Require((SendMessage(control, ControlWindow.StatusMessage, IntPtr.Zero, IntPtr.Zero).ToInt32() & 1) != 0, "Pause state was not applied.");
                using (Process quit = Process.Start(new ProcessStartInfo(ProductExecutablePath, args + " --quit") { UseShellExecute = false })) Require(quit.WaitForExit(4000) && quit.ExitCode == 0, "Quit command failed.");
                Require(child.WaitForExit(5000) && child.ExitCode == 0, "Service did not exit cleanly.");
                Require(!Native.IsWindow(control), "Control window survived process exit.");
            }
            finally
            {
                if (child != null)
                {
                    if (!child.HasExited)
                    {
                        if (control != IntPtr.Zero) ControlWindow.PostMessage(control, ControlWindow.QuitMessage, IntPtr.Zero, IntPtr.Zero);
                        if (!child.WaitForExit(3000)) child.Kill();
                    }
                    child.Dispose();
                }
            }
        }
        private static void DrawPreview(string path)
        {
            using (Bitmap image = new Bitmap(1400, 720))
            using (Graphics g = Graphics.FromImage(image))
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.FromArgb(227, 232, 218));
                using (Font heading = new Font("Microsoft YaHei UI", 27, FontStyle.Bold))
                using (Font note = new Font("Microsoft YaHei UI", 12))
                using (SolidBrush ink = new SolidBrush(Color.FromArgb(53, 69, 56)))
                {
                    g.DrawString("给 Windows 窗口，穿件毛衣。", heading, ink, 65, 40);
                    g.DrawString("WINDOW SWEATERS FOR WINDOWS  ·  实际针织渲染器效果预览", note, ink, 69, 104);
                    DrawSample(g, 100, 210, 550, 330, Color.FromArgb(93, 139, 121), "Zigzag", "A softer desktop.", "奶油锯齿 / 应用专属配色");
                    DrawSample(g, 750, 260, 520, 310, Color.FromArgb(183, 123, 94), "Diamonds", "One stitch at a time.", "菱形提花 / 可调针脚与宽度");
                    g.DrawString("透明边框 · 鼠标穿透 · 窗口跟随 · 托盘控制", note, ink, 69, 646);
                }
                image.Save(path, ImageFormat.Png);
            }
        }
        private static void DrawGallery(string path)
        {
            using (Bitmap image = new Bitmap(1440, 1300))
            using (Graphics g = Graphics.FromImage(image))
            using (Font title = new Font("Microsoft YaHei UI", 24, FontStyle.Bold))
            using (Font label = new Font("Microsoft YaHei UI", 13))
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(61, 76, 62)))
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.FromArgb(240, 240, 229));
                g.DrawString("十种搭配，让桌面柔软一点。", title, ink, 54, 33);
                Color[] yarns = { Color.FromArgb(108, 143, 119), Color.FromArgb(186, 132, 98), Color.FromArgb(125, 136, 167), Color.FromArgb(160, 130, 151), Color.FromArgb(183, 155, 105), Color.FromArgb(172, 120, 133), Color.FromArgb(104, 146, 153), Color.FromArgb(143, 149, 104) };
                for (int i = 0; i < Preferences.Patterns.Length; i++)
                {
                    int x = 78 + i % 4 * 348, y = 180 + i / 4 * 360;
                    string pattern = KnitRenderer.PatternFor(Preferences.Patterns[i], "code");
                    Color yarn = SeasonalThemes.IsTheme(pattern) ? SeasonalThemes.BaseColor(pattern) : yarns[i % yarns.Length];
                    using (Bitmap border = KnitRenderer.Border(240, 180, 32, 9, yarn, pattern, 4, false)) g.DrawImageUnscaled(border, x - 32, y - 32);
                    using (System.Drawing.Drawing2D.GraphicsPath rounded = KnitRenderer.Rounded(new RectangleF(x, y, 240, 180), 9))
                    using (SolidBrush paper = new SolidBrush(Color.FromArgb(255, 252, 244))) g.FillPath(paper, rounded);
                    g.DrawString(Preferences.PatternNames[i], label, ink, x + 36, y + 73);
                    g.DrawString(Preferences.Patterns[i], label, ink, x + 35, y + 225);
                }
                g.DrawString("Window Sweaters for Windows 0.1.0 · 由实际程序渲染器生成", label, ink, 54, 1233);
                image.Save(path, ImageFormat.Png);
            }
        }
        private static void DrawSample(Graphics g, int x, int y, int w, int h, Color color, string pattern, string title, string caption)
        {
            using (Bitmap border = KnitRenderer.Border(w, h, 32, 12, color, pattern, 7, false)) g.DrawImageUnscaled(border, x - 32, y - 32);
            using (System.Drawing.Drawing2D.GraphicsPath round = KnitRenderer.Rounded(new RectangleF(x, y, w, h), 12))
            using (SolidBrush paper = new SolidBrush(Color.FromArgb(255, 252, 243))) g.FillPath(paper, round);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(194, 158, 128)))
            for (int i = 0; i < 3; i++) g.FillEllipse(dot, x + 25 + i * 18, y + 22, 8, 8);
            using (Font heading = new Font("Segoe UI", 24, FontStyle.Bold))
            using (Font body = new Font("Microsoft YaHei UI", 12))
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(67, 79, 66)))
            {
                g.DrawString(title, heading, ink, x + 35, y + 107);
                g.DrawString(caption, body, ink, x + 39, y + 174);
            }
        }
    }
}
