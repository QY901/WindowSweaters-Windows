using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WindowSweaters
{
    internal static class StartupRegistration
    {
        private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "WindowSweatersWindows";
        internal static bool Enabled
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Key))
                    return key != null && String.Equals(key.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
            }
        }
        private static string Command { get { return "\"" + Application.ExecutablePath + "\" --background" + (Preferences.OverrideFolder == null ? "" : " --data-dir \"" + Preferences.Folder + "\""); } }
        internal static void Set(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Key))
            {
                if (enabled) key.SetValue(Name, Command, RegistryValueKind.String);
                else key.DeleteValue(Name, false);
            }
        }
    }
    internal sealed class ControlWindow : NativeWindow, IDisposable
    {
        internal const int OpenMessage = 0x8002, PauseMessage = 0x8003, QuitMessage = 0x8004, StatusMessage = 0x8005;
        private string hotkeyStatus = "未启用";
        internal string HotkeyStatus { get { return L.T(hotkeyStatus); } }
        private readonly Action open, pause, quit;
        private bool registered;
        private bool? requested;
        private readonly int taskbarCreated;
        internal event Action TaskbarCreated;
        internal Func<int> QueryState;
        internal ControlWindow(string title, Action show, Action toggle, Action exit)
        {
            open = show; pause = toggle; quit = exit;
            CreateHandle(new CreateParams { Caption = title, ExStyle = Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE });
            taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        }
        internal void Hotkey(bool enabled)
        {
            if (requested == enabled) return;
            requested = enabled;
            if (registered) { UnregisterHotKey(Handle, 1); registered = false; }
            if (!enabled) { hotkeyStatus = "快捷键已关闭"; return; }
            registered = RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.S);
            hotkeyStatus = registered ? "Ctrl + Alt + S · 暂停 / 继续" : "Ctrl + Alt + S 已被其他程序占用，可使用托盘菜单";
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == OpenMessage) { open(); return; }
            if (m.Msg == PauseMessage || m.Msg == 0x312) { pause(); return; }
            if (m.Msg == QuitMessage || m.Msg == 0x10) { quit(); return; }
            if (m.Msg == StatusMessage) { m.Result = new IntPtr(QueryState == null ? 0 : QueryState()); return; }
            if (m.Msg == taskbarCreated && TaskbarCreated != null) TaskbarCreated();
            base.WndProc(ref m);
        }
        public void Dispose() { if (registered) UnregisterHotKey(Handle, 1); DestroyHandle(); }
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam);
    }
    internal static class Diagnostics
    {
        internal static string Describe(WindowManager manager, string hotkey)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Window Sweaters for Windows 0.1.0");
            text.AppendLine("Language: " + manager.Settings.Language);
            text.AppendLine("Process integrity level: " + RuntimeAccess.IntegrityLevel + "; limited: " + RuntimeAccess.Limited);
            text.AppendLine("Time: " + DateTimeOffset.Now.ToString("o"));
            text.AppendLine("OS: " + Environment.OSVersion + " / " + (Environment.Is64BitProcess ? "64-bit" : "32-bit"));
            text.AppendLine("Mode: " + manager.Settings.Performance + "; timer: " + manager.TimerInterval + " ms");
            text.AppendLine("Tracked windows: " + manager.Borders.Count + "; layered strips: " + manager.Borders.Values.Sum(x => x.SurfaceCount));
            text.AppendLine("Alpha surface bytes (estimate): " + manager.SurfaceBytes);
            using (Process process = Process.GetCurrentProcess()) text.AppendLine("Private bytes: " + process.PrivateMemorySize64);
            text.AppendLine("Tile cache: " + KnitRenderer.CacheCount + " / 48; bytes: " + KnitRenderer.CacheBytes + " / " + KnitRenderer.CacheLimitBytes + "; builds: " + KnitRenderer.TileBuilds + "; hits: " + KnitRenderer.TileHits);
            text.AppendLine("Scans: " + manager.ScanCount + "; follows: " + manager.FollowCount + "; position follows: " + manager.PositionFollowCount + "; errors: " + manager.FailureCount);
            text.AppendLine("Last scan: enumerated " + manager.EnumeratedWindows + "; eligible " + manager.EligibleWindows);
            if (!String.IsNullOrEmpty(manager.LastDiscoverError)) text.AppendLine("Last discover error: " + manager.LastDiscoverError);
            text.AppendLine("Paused: " + manager.Paused + "; fullscreen suspended: " + manager.FullscreenSuspended);
            text.AppendLine("Hotkey: " + hotkey);
            foreach (Screen screen in Screen.AllScreens)
                text.AppendLine("Display: " + screen.Bounds + "; working area: " + screen.WorkingArea + "; primary: " + screen.Primary);
            return text.ToString();
        }
        internal static void OpenFolder()
        {
            Directory.CreateDirectory(Preferences.Folder);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Preferences.Folder + "\"") { UseShellExecute = true });
        }
    }
}
