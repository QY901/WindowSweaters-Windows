using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;

namespace WindowSweaters
{
    internal static class Program
    {
        [STAThread]
        internal static int Main(string[] args)
        {
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (Array.IndexOf(args, "--portable") >= 0 || File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable.flag")))
                Preferences.OverrideFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
            int dataArg = Array.IndexOf(args, "--data-dir");
            if (dataArg >= 0)
            {
                if (dataArg + 1 >= args.Length) return 2;
                Preferences.OverrideFolder = Path.GetFullPath(args[dataArg + 1]);
            }
            string identity = AppColors.Hash(Path.GetFullPath(Preferences.Folder).ToLowerInvariant()).ToString("x8");
            string title = "WindowSweaters.Control." + identity;
            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\WindowSweaters.Windows." + identity, out created))
            {
                if (!created)
                {
                    IntPtr existing = IntPtr.Zero;
                    for (int attempt = 0; attempt < 20 && existing == IntPtr.Zero; attempt++)
                    { existing = ControlWindow.FindWindow(null, title); if (existing == IntPtr.Zero) Thread.Sleep(50); }
                    if (existing == IntPtr.Zero) return 1;
                    uint pid; Native.GetWindowThreadProcessId(existing, out pid); Native.AllowSetForegroundWindow(pid);
                    int message = Array.IndexOf(args, "--quit") >= 0 ? ControlWindow.QuitMessage : Array.IndexOf(args, "--pause") >= 0 ? ControlWindow.PauseMessage : ControlWindow.OpenMessage;
                    if (Array.IndexOf(args, "--background") < 0 || message != ControlWindow.OpenMessage)
                        ControlWindow.PostMessage(existing, message, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                if (Array.IndexOf(args, "--quit") >= 0 || Array.IndexOf(args, "--pause") >= 0) return 1;
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    AppLog.Write("ui", e.Exception);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                { AppLog.Write("fatal", e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject.ToString())); };
                try
                {
                    using (SweaterContext context = new SweaterContext(Array.IndexOf(args, "--background") >= 0, title)) Application.Run(context);
                }
                finally { KnitRenderer.ClearCache(); mutex.ReleaseMutex(); }
            }
            return 0;
        }
    }

    internal sealed class SweaterContext : ApplicationContext
    {
        private readonly WindowManager manager;
        private readonly NotifyIcon tray;
        private readonly Icon icon;
        private SettingsForm panel;
        private readonly ToolStripMenuItem pause;
        private readonly ControlWindow control;
        private readonly System.Windows.Forms.Timer stateTimer;
        private bool exiting;
        internal SweaterContext(bool background, string title)
        {
            manager = new WindowManager(Preferences.Load());
            icon = MakeIcon();
            control = new ControlWindow(title, Open, TogglePause, ExitThread);
            control.QueryState = delegate { return (manager.Paused ? 1 : 0) | (panel != null && !panel.IsDisposed && panel.Visible ? 2 : 0); };
            control.Hotkey(manager.Settings.HotkeyEnabled);
            manager.SettingsChanged += delegate { control.Hotkey(manager.Settings.HotkeyEnabled); };
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(L.T("打开控制面板"), null, delegate { Open(); });
            pause = new ToolStripMenuItem(L.T("暂停毛衣效果"), null, delegate { TogglePause(); });
            menu.Items.Add(pause);
            bool syncingMenu = false;
            ToolStripMenuItem patternMenu = new ToolStripMenuItem(L.T("切换花纹"));
            for (int idx = 0; idx < Preferences.Patterns.Length; idx++)
            {
                string patId = Preferences.Patterns[idx];
                string patName = Preferences.PatternNames[idx];
                ToolStripMenuItem patItem = new ToolStripMenuItem(patName) { Tag = L.Source(patName) };
                patItem.Click += delegate
                {
                    manager.Settings.Pattern = patId; manager.Changed();
                    string error;
                    if (!manager.Settings.Save(out error)) tray.ShowBalloonTip(5000, L.T("设置保存失败"), error, ToolTipIcon.Warning);
                };
                patternMenu.DropDownItems.Add(patItem);
            }
            menu.Items.Add(patternMenu);
            ToolStripMenuItem active = new ToolStripMenuItem(L.T("仅装饰当前焦点窗口")) { Checked = manager.Settings.ActiveOnly, CheckOnClick = true };
            active.CheckedChanged += delegate
            {
                if (syncingMenu) return;
                manager.Settings.ActiveOnly = active.Checked; manager.Changed();
                string error;
                if (!manager.Settings.Save(out error)) tray.ShowBalloonTip(5000, L.T("设置保存失败"), error, ToolTipIcon.Warning);
            };
            menu.Items.Add(active);
            menu.Items.Add(L.T("切换当前窗口毛衣"), null, delegate
            {
                IntPtr fg = Native.GetForegroundWindow();
                if (fg == IntPtr.Zero) return;
                uint pid; Native.GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || pid == (uint)Process.GetCurrentProcess().Id) return;
                try
                {
                    using (Process p = Process.GetProcessById((int)pid))
                    {
                        string key = Preferences.AppKey(p.ProcessName);
                        if (key.Length == 0) return;
                        manager.Settings.SetEnabled(key, manager.Settings.IsExcluded(key));
                        manager.Changed();
                        string error;
                        if (!manager.Settings.Save(out error)) tray.ShowBalloonTip(5000, L.T("设置保存失败"), error, ToolTipIcon.Warning);
                    }
                }
                catch { }
            });
            menu.Opening += delegate
            {
                syncingMenu = true;
                active.Checked = manager.Settings.ActiveOnly; pause.Checked = manager.Paused;
                for (int i = 0; i < patternMenu.DropDownItems.Count && i < Preferences.Patterns.Length; i++)
                {
                    ToolStripMenuItem pi = patternMenu.DropDownItems[i] as ToolStripMenuItem;
                    if (pi != null) pi.Checked = manager.Settings.Pattern == Preferences.Patterns[i];
                }
                syncingMenu = false;
            };
            menu.Items.Add(L.T("打开设置目录"), null, delegate { Diagnostics.OpenFolder(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("退出 Window Sweaters"), null, delegate { ExitThread(); });
            foreach (ToolStripItem item in menu.Items) if (!(item is ToolStripSeparator)) item.Tag = L.Source(item.Text);
            tray = new NotifyIcon { Icon = icon, Visible = true, Text = L.T("Window Sweaters · 双击打开面板"), ContextMenuStrip = menu };
            control.TaskbarCreated += delegate { tray.Visible = false; tray.Visible = true; };
            tray.DoubleClick += delegate { Open(); };
            manager.SettingsChanged += delegate
            {
                foreach (ToolStripItem item in menu.Items) if (item.Tag is string) item.Text = L.T((string)item.Tag);
                foreach (ToolStripItem sub in patternMenu.DropDownItems) if (sub.Tag is string) sub.Text = L.T((string)sub.Tag);
                tray.Text = manager.Paused ? L.T("Window Sweaters · 已暂停") : L.T("Window Sweaters · 双击打开面板");
            };
            stateTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            stateTimer.Tick += delegate
            {
                pause.Checked = manager.Paused;
                tray.Text = manager.Paused ? L.T("Window Sweaters · 已暂停") : manager.FullscreenSuspended ? L.T("Window Sweaters · 全屏中，已收起") : L.T("Window Sweaters · 双击打开面板");
            };
            stateTimer.Start();
            if (RuntimeAccess.Limited) tray.ShowBalloonTip(10000, "Window Sweaters", RuntimeAccess.Notice, ToolTipIcon.Warning);
            if (!background) Open();
        }
        private void TogglePause()
        {
            manager.Paused = !manager.Paused; pause.Checked = manager.Paused;
            tray.Text = manager.Paused ? L.T("Window Sweaters · 已暂停") : L.T("Window Sweaters · 双击打开面板");
            manager.Tick();
        }
        private void Open()
        {
            manager.RefreshWindows();
            if (panel == null || panel.IsDisposed)
            {
                panel = new SettingsForm(manager, TogglePause, delegate { return control.HotkeyStatus; });
                panel.Icon = icon;
                panel.FormClosed += delegate { panel = null; };
            }
            panel.Show();
            if (panel.WindowState == FormWindowState.Minimized) panel.WindowState = FormWindowState.Normal;
            panel.Activate();
        }
        protected override void ExitThreadCore()
        {
            if (exiting) return;
            exiting = true; stateTimer.Stop(); stateTimer.Dispose();
            if (panel != null && !panel.IsDisposed) panel.Close();
            manager.Dispose(); control.Dispose(); tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); icon.Dispose();
            base.ExitThreadCore();
        }
        private static Icon MakeIcon()
        {
            using (Bitmap bitmap = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush wool = new SolidBrush(Color.FromArgb(98, 143, 119))) g.FillEllipse(wool, 3, 5, 25, 23);
                using (Pen strand = new Pen(Color.FromArgb(240, 232, 204), 1.5f))
                {
                    for (int i = 0; i < 4; i++) g.DrawArc(strand, 3 + i * 4, 5, 13, 23, 95, 160);
                    g.DrawLine(strand, 5, 7, 28, 27); g.DrawLine(strand, 7, 27, 26, 6);
                }
                IntPtr handle = bitmap.GetHicon();
                try { using (Icon source = Icon.FromHandle(handle)) return (Icon)source.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    }
}
