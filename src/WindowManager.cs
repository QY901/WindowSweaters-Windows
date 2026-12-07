using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowSweaters
{
    internal sealed class WindowManager : IDisposable
    {
        internal readonly Dictionary<IntPtr, Overlay> Borders = new Dictionary<IntPtr, Overlay>();
        internal readonly Preferences Settings;
        internal readonly bool IsVerification;
        internal bool Paused, FullscreenSuspended;
        private volatile bool sessionLocked, displayChanged;
        internal int Revision, FailureCount, ScanCount, FollowCount, PositionFollowCount;
        internal string LastDiscoverError;
        internal int EnumeratedWindows, EligibleWindows;
        internal event Action SettingsChanged;
        private readonly Timer timer = new Timer();
        private readonly int ownPid = Process.GetCurrentProcess().Id;
        private readonly int onlyPid;
        private readonly Native.WinEventProc callback;
        private readonly IntPtr foregroundHook, objectHook;
        private readonly HashSet<IntPtr> pending = new HashSet<IntPtr>();
        private readonly HashSet<IntPtr> moving = new HashSet<IntPtr>();
        private readonly List<IntPtr> destroyed = new List<IntPtr>();
        private bool discoverDirty = true, refreshAll = true, disposed, ticking, positionFollowing;
        private DateTime lastScan = DateTime.MinValue, lastMaintenance = DateTime.MinValue, lastActivity = DateTime.UtcNow;
        private IntPtr lastActive;
        internal int TimerInterval { get { return timer.Interval; } }
        internal long SurfaceBytes { get { return Borders.Values.Sum(x => x.SurfaceBytes); } }
        internal WindowManager(Preferences settings, int restrictToPid = 0)
        {
            Settings = settings; L.Language = settings.Language; onlyPid = restrictToPid; IsVerification = restrictToPid != 0;
            callback = OnWindowEvent;
            foregroundHook = Native.SetWinEventHook(3, 0x17, IntPtr.Zero, callback, 0, 0, 2);
            objectHook = Native.SetWinEventHook(0x8000, 0x8017, IntPtr.Zero, callback, 0, 0, 2);
            timer.Interval = 33;
            timer.Tick += delegate { Tick(false); };
            SystemEvents.SessionSwitch += SessionSwitch;
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
            timer.Start();
        }
        private void SessionSwitch(object sender, SessionSwitchEventArgs args)
        {
            if (args.Reason == SessionSwitchReason.SessionLock || args.Reason == SessionSwitchReason.SessionLogoff) sessionLocked = true;
            if (args.Reason == SessionSwitchReason.SessionUnlock || args.Reason == SessionSwitchReason.SessionLogon) sessionLocked = false;
            displayChanged = true;
        }
        private void DisplayChanged(object sender, EventArgs args) { displayChanged = true; }
        private void OnWindowEvent(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time)
        {
            if (disposed || obj != 0 || child != 0 || hwnd == IntPtr.Zero) return;
            uint pid; Native.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == ownPid || (onlyPid != 0 && pid != onlyPid && evt != 3)) return;
            bool moveBoundary = evt == Native.EVENT_SYSTEM_MOVESIZESTART || evt == Native.EVENT_SYSTEM_MOVESIZEEND;
            if ((evt < 0x8000 && !moveBoundary) || evt == 0x8004) refreshAll = true;
            if (!moveBoundary && evt != 0x800B && evt != 0x800A && evt != 0x800C && evt != 0x800E) discoverDirty = true;
            Overlay overlay;
            if (Borders.TryGetValue(hwnd, out overlay))
            {
                if (evt == Native.EVENT_SYSTEM_MOVESIZESTART) moving.Add(hwnd);
                if (evt == Native.EVENT_SYSTEM_MOVESIZEEND) moving.Remove(hwnd);
                pending.Add(hwnd);
                if (!ticking && !positionFollowing && (evt == Native.EVENT_OBJECT_LOCATIONCHANGE || moveBoundary))
                {
                    // Out-of-context hooks are asynchronous already. Do not add a
                    // 16/33/66 ms timer delay to every drag location notification.
                    try
                    {
                        positionFollowing = true;
                        if (Suppressed(overlay, Native.GetForegroundWindow())) overlay.ReleaseSurfaces();
                        else if (DateTime.UtcNow >= overlay.RetryAfter && overlay.FollowPosition(Settings.HideWhileResizing))
                        { PositionFollowCount++; }
                    }
                    catch (Exception error) { FollowFailed(overlay, error); }
                    finally { positionFollowing = false; }
                }
            }
            else if (evt == 0x800B) discoverDirty = true;
            lastActivity = DateTime.UtcNow;
            SetTimerInterval(moving.Count > 0 ? 16 : ActiveInterval());
        }
        private void SetTimerInterval(int interval) { if (timer.Interval != interval) timer.Interval = interval; }
        private bool Suppressed(Overlay overlay, IntPtr active)
        {
            return Paused || sessionLocked || FullscreenSuspended || Settings.IsExcluded(overlay.AppName) || (Settings.ActiveOnly && overlay.Target != active);
        }
        private void FollowFailed(Overlay overlay, Exception error)
        {
            overlay.Conceal(); overlay.RetryAfter = DateTime.UtcNow.AddSeconds(3); FailureCount++;
            AppLog.Write("overlay " + overlay.AppName, error);
        }
        private int ActiveInterval()
        {
            bool battery = Settings.BatterySaver && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
            return Settings.Performance == "Eco" || battery ? 66 : Settings.Performance == "Smooth" ? 16 : 33;
        }
        internal void Changed()
        {
            Settings.Normalize(); L.Language = Settings.Language; Revision++; refreshAll = true; lastActivity = DateTime.UtcNow;
            Tick();
            if (SettingsChanged != null) SettingsChanged();
        }
        private bool Eligible(IntPtr hwnd)
        {
            uint pid; Native.GetWindowThreadProcessId(hwnd, out pid);
            if (onlyPid != 0 && pid != onlyPid) return false;
            if (pid == ownPid || !Native.IsWindowVisible(hwnd)) return false;
            int style = Native.GetWindowLong(hwnd, Native.GWL_STYLE), ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            if ((style & 0x40000000) != 0 || (ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE)) != 0) return false;
            if (Native.GetWindow(hwnd, 4) != IntPtr.Zero && (ex & 0x40000) == 0) return false;
            if ((style & 0x00C00000) == 0 && (style & 0x00040000) == 0 && (style & 0x00030000) == 0) return false;
            int cloaked = 0;
            try { if (Native.DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) == 0 && cloaked != 0) return false; } catch { }
            string cls = Native.ClassName(hwnd);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls == "Windows.UI.Core.CoreWindow" || cls == "ApplicationFrameTitleBarWindow") return false;
            if (Native.Title(hwnd).Length == 0) return false;
            if (Native.IsIconic(hwnd)) return true;
            Native.RECT rect = Native.Frame(hwnd);
            return rect.Width >= 100 && rect.Height >= 60;
        }
        private void Discover()
        {
            LastDiscoverError = null; EnumeratedWindows = EligibleWindows = 0;
            HashSet<IntPtr> found = new HashSet<IntPtr>();
            Dictionary<uint, string[]> processes = new Dictionary<uint, string[]>();
            bool enumerated = Native.EnumWindows(delegate(IntPtr hwnd, IntPtr ignored)
            {
                try
                {
                    EnumeratedWindows++;
                    if (!Eligible(hwnd)) return true;
                    EligibleWindows++;
                    found.Add(hwnd);
                    uint pid; Native.GetWindowThreadProcessId(hwnd, out pid);
                    Overlay existing;
                    if (Borders.TryGetValue(hwnd, out existing))
                    {
                        if (existing.ProcessId == pid) return true;
                        existing.Dispose(); Borders.Remove(hwnd);
                    }
                    if (Borders.Count >= 64) return true;
                    string[] info;
                    if (!processes.TryGetValue(pid, out info))
                    {
                        using (Process process = Process.GetProcessById((int)pid))
                        {
                            string path = null;
                            try { path = process.MainModule.FileName; } catch { }
                            info = new string[] { process.ProcessName.ToLowerInvariant(), path };
                            processes[pid] = info;
                        }
                    }
                    Borders.Add(hwnd, new Overlay(hwnd, info[0], info[1])); pending.Add(hwnd);
                }
                catch (Exception error) { FailureCount++; LastDiscoverError = error.GetType().Name + ": " + error.Message; AppLog.Write("discover", error); }
                return true;
            }, IntPtr.Zero);
            if (!enumerated)
            {
                Win32Exception error = new Win32Exception(Marshal.GetLastWin32Error(), "EnumWindows failed.");
                FailureCount++; LastDiscoverError = error.Message; AppLog.Write("discover enumeration", error);
                lastScan = DateTime.UtcNow; discoverDirty = true; ScanCount++; return;
            }
            foreach (IntPtr hwnd in Borders.Keys.ToArray())
                if (!found.Contains(hwnd)) { Borders[hwnd].Dispose(); Borders.Remove(hwnd); pending.Remove(hwnd); moving.Remove(hwnd); }
            lastScan = DateTime.UtcNow; discoverDirty = false; ScanCount++;
        }
        internal static bool IsFullscreen(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return false;
            string cls = Native.ClassName(hwnd);
            if (cls == "Progman" || cls == "WorkerW" || cls.StartsWith("Shell_", StringComparison.Ordinal)) return false;
            Native.RECT r = Native.Frame(hwnd);
            Rectangle screen = Screen.FromHandle(hwnd).Bounds;
            return r.Left <= screen.Left && r.Top <= screen.Top && r.Right >= screen.Right && r.Bottom >= screen.Bottom;
        }
        internal string[] AppNames()
        {
            return Borders.Values.Select(x => x.AppName).Concat(Settings.Excluded).Concat(Settings.Rules.Select(x => x.App))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToArray();
        }
        internal void RefreshWindows()
        {
            lastScan = DateTime.MinValue; discoverDirty = refreshAll = true;
            Tick();
        }
        internal void Tick() { Tick(true); }
        private void Tick(bool force)
        {
            if (disposed || ticking) return;
            ticking = true;
            try
            {
                DateTime now = DateTime.UtcNow;
                if (displayChanged) { displayChanged = false; discoverDirty = refreshAll = true; }
                double elapsed = (now - lastScan).TotalMilliseconds;
                if (elapsed > 3000 || (discoverDirty && elapsed > 150)) Discover();
                IntPtr active = Native.GetForegroundWindow();
                if (active != lastActive) { refreshAll = true; lastActive = active; }
                bool suspended = Settings.PauseOnFullscreen && IsFullscreen(active);
                if (FullscreenSuspended != suspended) { FullscreenSuspended = suspended; refreshAll = true; }
                bool all = force || refreshAll || (now - lastMaintenance).TotalMilliseconds > 1000;
                if (all) { lastMaintenance = now; refreshAll = false; }
                destroyed.Clear();
                foreach (Overlay overlay in Borders.Values)
                {
                    if (!Native.IsWindow(overlay.Target)) { destroyed.Add(overlay.Target); continue; }
                    if (!all && !pending.Contains(overlay.Target) && !overlay.NeedsFollow && !moving.Contains(overlay.Target)) continue;
                    pending.Remove(overlay.Target);
                    if (Suppressed(overlay, active))
                    { overlay.ReleaseSurfaces(); continue; }
                    if (now < overlay.RetryAfter) continue;
                    try { overlay.Follow(Settings, Revision, overlay.Target == active); FollowCount++; }
                    catch (Exception error)
                    { FollowFailed(overlay, error); }
                }
                foreach (IntPtr target in destroyed)
                {
                    Borders[target].Dispose(); Borders.Remove(target); pending.Remove(target); moving.Remove(target);
                }
                SetTimerInterval(Paused ? 250 : moving.Count > 0 ? 16 : (now - lastActivity).TotalMilliseconds > 450 ? 250 : ActiveInterval());
            }
            finally { ticking = false; }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; timer.Stop(); timer.Dispose();
            SystemEvents.SessionSwitch -= SessionSwitch;
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            if (foregroundHook != IntPtr.Zero) Native.UnhookWinEvent(foregroundHook);
            if (objectHook != IntPtr.Zero) Native.UnhookWinEvent(objectHook);
            foreach (Overlay overlay in Borders.Values) overlay.Dispose();
            Borders.Clear(); pending.Clear(); moving.Clear();
        }
    }
}
