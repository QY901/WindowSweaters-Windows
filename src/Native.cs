using System;
using System.Runtime.InteropServices;
using System.Text;

namespace WindowSweaters
{
    internal static class Native
    {
        internal const int GWL_EXSTYLE = -20, GWL_STYLE = -16;
        internal const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20;
        internal const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        internal const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;
        internal const uint SWP_NOOWNERZORDER = 0x200, SWP_NOSENDCHANGING = 0x400;
        internal const uint SWP_SHOWWINDOW = 0x40;
        internal const uint EVENT_SYSTEM_FOREGROUND = 3, EVENT_OBJECT_CREATE = 0x8000, EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        internal const uint EVENT_SYSTEM_MOVESIZESTART = 0xA, EVENT_SYSTEM_MOVESIZEEND = 0xB;
        internal const int WM_NCHITTEST = 0x84, WM_MOUSEACTIVATE = 0x21, HTTRANSPARENT = -1, MA_NOACTIVATE = 3;
        internal delegate bool EnumProc(IntPtr hwnd, IntPtr param);
        internal delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time);

        [StructLayout(LayoutKind.Sequential)] internal struct RECT
        {
            public int Left, Top, Right, Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }
        [StructLayout(LayoutKind.Sequential)] internal struct POINT
        {
            public int X, Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }
        [StructLayout(LayoutKind.Sequential)] internal struct SIZE
        {
            public int Width, Height;
            public SIZE(int w, int h) { Width = w; Height = h; }
        }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] internal struct BLENDFUNCTION
        {
            public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)] internal static extern bool EnumWindows(EnumProc proc, IntPtr param);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll", SetLastError = true)] internal static extern IntPtr BeginDeferWindowPos(int count);
        [DllImport("user32.dll", SetLastError = true)] internal static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool EndDeferWindowPos(IntPtr batch);
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool AllowSetForegroundWindow(uint pid);
        [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] internal static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);
        [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dest, ref POINT point, ref SIZE size, IntPtr src, ref POINT origin, int key, ref BLENDFUNCTION blend, int flags);

        internal static RECT Frame(IntPtr hwnd)
        {
            RECT rect;
            if (DwmGetWindowAttribute(hwnd, 9, out rect, Marshal.SizeOf(typeof(RECT))) != 0)
                GetWindowRect(hwnd, out rect);
            return rect;
        }
        internal static string Title(IntPtr hwnd)
        {
            StringBuilder value = new StringBuilder(512);
            GetWindowText(hwnd, value, value.Capacity);
            return value.ToString();
        }
        internal static string ClassName(IntPtr hwnd)
        {
            StringBuilder value = new StringBuilder(256);
            GetClassName(hwnd, value, value.Capacity);
            return value.ToString();
        }
        internal static float Scale(IntPtr hwnd)
        {
            try { return Math.Max(1, GetDpiForWindow(hwnd)) / 96f; }
            catch (EntryPointNotFoundException) { return 1f; }
        }
        internal static void ApplyCaptionTheme(IntPtr hwnd, System.Drawing.Color caption, System.Drawing.Color text)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int capRef = caption.R | (caption.G << 8) | (caption.B << 16);
                int txtRef = text.R | (text.G << 8) | (text.B << 16);
                DwmSetWindowAttribute(hwnd, 35, ref capRef, 4);
                DwmSetWindowAttribute(hwnd, 36, ref txtRef, 4);
            }
            catch { }
        }
    }
}
