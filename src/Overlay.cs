using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowSweaters
{
    // Four non-overlapping strips avoid retaining a full window-sized alpha bitmap.
    internal sealed class Overlay : IDisposable
    {
        internal readonly IntPtr Target;
        internal readonly uint ProcessId;
        internal readonly string AppName, AppPath;
        private readonly BorderSurface[] surfaces = new BorderSurface[4];
        private Rectangle[] parts;
        private string renderKey;
        private int observedWidth, observedHeight;
        private DateTime resizedAt;
        private DateTime renderedAt;
        private int renderedWidth, renderedHeight;
        private bool disposed;
        private Native.RECT anchoredWindow, anchoredFrame;
        private float anchoredScale;
        private int anchoredBand;
        private bool hasAnchor;
        internal bool NeedsFollow;
        internal int RenderCount;
        internal long SurfaceBytes;
        internal DateTime RetryAfter;
        internal int SurfaceCount { get { return surfaces.Count(x => x != null); } }
        internal IntPtr Handle { get { return surfaces[0] == null ? IntPtr.Zero : surfaces[0].Handle; } }
        internal IntPtr[] Handles { get { return surfaces.Select(x => x == null ? IntPtr.Zero : x.Handle).ToArray(); } }
        internal Rectangle Bounds
        {
            get
            {
                Rectangle result = Rectangle.Empty;
                foreach (BorderSurface surface in surfaces)
                {
                    if (surface == null) continue;
                    Native.RECT r; Native.GetWindowRect(surface.Handle, out r);
                    Rectangle rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    result = result.IsEmpty ? rect : Rectangle.Union(result, rect);
                }
                return result;
            }
        }
        internal Overlay(IntPtr target, string app, string path)
        {
            Target = target; AppName = app; AppPath = path;
            uint pid; Native.GetWindowThreadProcessId(target, out pid); ProcessId = pid;
        }
        internal void Conceal()
        {
            foreach (BorderSurface surface in surfaces) if (surface != null) surface.Conceal();
        }
        // Hiding a layered HWND retains its bitmap. Destroy long-term hidden surfaces
        // so Windows can reclaim that backing store; restore renders them on demand.
        internal void ReleaseSurfaces()
        {
            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] != null) { surfaces[i].Dispose(); surfaces[i] = null; }
            }
            parts = null; renderKey = null; SurfaceBytes = 0; hasAnchor = false; NeedsFollow = false;
        }
        private void EnsureSurfaces()
        {
            if (surfaces[0] != null) return;
            try { for (int i = 0; i < surfaces.Length; i++) surfaces[i] = new BorderSurface(); }
            catch { ReleaseSurfaces(); throw; }
        }
        // LOCATIONCHANGE is delivered before the next maintenance timer tick. Move only
        // existing surfaces here: never allocate textures or enumerate other applications.
        internal bool FollowPosition(bool hideWhileResizing)
        {
            if (disposed || !hasAnchor || parts == null || surfaces.Any(s => !s.IsShown)) return false;
            if (!Native.IsWindow(Target) || !Native.IsWindowVisible(Target) || Native.IsIconic(Target) || Native.IsZoomed(Target))
            { ReleaseSurfaces(); return true; }
            Native.RECT window;
            if (!Native.GetWindowRect(Target, out window)) { Conceal(); return false; }
            if (window.Width != anchoredWindow.Width || window.Height != anchoredWindow.Height || Native.Scale(Target) != anchoredScale)
            {
                if (hideWhileResizing) Conceal();
                NeedsFollow = true; return false;
            }
            // DWM extended-frame coordinates can lag during interactive movement. Keep
            // their calibrated inset, but translate with the current USER32 window rect.
            Native.RECT frame = TranslateFrame(window);
            PlaceParts(frame.Left - anchoredBand, frame.Top - anchoredBand);
            return true;
        }
        private Native.RECT TranslateFrame(Native.RECT window)
        {
            int dx = window.Left - anchoredWindow.Left, dy = window.Top - anchoredWindow.Top;
            return new Native.RECT { Left = anchoredFrame.Left + dx, Top = anchoredFrame.Top + dy,
                Right = window.Right - (anchoredWindow.Right - anchoredFrame.Right),
                Bottom = window.Bottom - (anchoredWindow.Bottom - anchoredFrame.Bottom) };
        }
        private void PlaceParts(int x, int y)
        {
            bool changed = false;
            IntPtr after = Target;
            for (int i = 0; i < surfaces.Length; i++)
            {
                changed |= surfaces[i].NeedsPlacement(after, x + parts[i].X, y + parts[i].Y);
                after = surfaces[i].Handle;
            }
            if (!changed) return;
            // Present all four strips as one window-position batch, including showing
            // previously hidden strips, rather than exposing four intermediate positions.
            IntPtr batch = Native.BeginDeferWindowPos(surfaces.Length);
            if (batch == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "BeginDeferWindowPos failed.");
            after = Target;
            for (int i = 0; i < surfaces.Length; i++)
            {
                batch = Native.DeferWindowPos(batch, surfaces[i].Handle, after, x + parts[i].X, y + parts[i].Y, 0, 0,
                    Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_SHOWWINDOW);
                if (batch == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "DeferWindowPos failed for strip " + i);
                after = surfaces[i].Handle;
            }
            if (!Native.EndDeferWindowPos(batch)) throw new Win32Exception(Marshal.GetLastWin32Error(), "EndDeferWindowPos failed.");
            foreach (BorderSurface surface in surfaces) surface.MarkShown();
        }
        internal void Follow(Preferences settings, int revision, bool active)
        {
            NeedsFollow = false;
            if (disposed) return;
            if (!Native.IsWindow(Target)) { ReleaseSurfaces(); return; }
            int cloaked;
            Native.DwmGetWindowAttribute(Target, 14, out cloaked, 4);
            if (!Native.IsWindowVisible(Target) || Native.IsIconic(Target) || Native.IsZoomed(Target) || cloaked != 0)
            { ReleaseSurfaces(); return; }
            Native.RECT window;
            if (!Native.GetWindowRect(Target, out window)) { Conceal(); return; }
            float scale = Native.Scale(Target);
            Native.RECT rect = hasAnchor && scale == anchoredScale
                ? TranslateFrame(window) : Native.Frame(Target);
            if (rect.Width < 100 || rect.Height < 60 || rect.Width > 16000 || rect.Height > 16000 || WindowManager.IsFullscreen(Target))
            { ReleaseSurfaces(); return; }

            if (observedWidth != rect.Width || observedHeight != rect.Height)
            {
                observedWidth = rect.Width; observedHeight = rect.Height; resizedAt = DateTime.UtcNow;
            }
            if (settings.HideWhileResizing && renderKey != null && (DateTime.UtcNow - resizedAt).TotalMilliseconds < 130)
            { NeedsFollow = true; Conceal(); return; }

            int band = Math.Max(4, (int)Math.Round(settings.WidthFor(AppName) * scale));
            bool dim = !active && settings.DimInactive;
            int preference;
            float radius = 0;
            if (Native.DwmGetWindowAttribute(Target, 33, out preference, 4) == 0 && preference != 1)
                radius = (preference == 3 ? 4 : 8) * scale;
            string pattern = settings.PatternFor(AppName);
            Color color = settings.ColorFor(AppName, AppPath);
            string key = rect.Width + "/" + rect.Height + "/" + band + "/" + radius + "/" + color.ToArgb() + "/" + pattern + "/" + (settings.Stitch * scale) + "/" + dim;
            int x = rect.Left - band, y = rect.Top - band;
            if (renderKey != key)
            {
                // Keep the last uploaded strips visible during live resizing. Limit
                // expensive bitmap uploads to 30 Hz while position-only drag stays immediate.
                if (renderKey != null && (rect.Width != renderedWidth || rect.Height != renderedHeight) && !settings.HideWhileResizing && (DateTime.UtcNow - renderedAt).TotalMilliseconds < 33)
                { NeedsFollow = true; PlaceParts(x, y); return; }
                Rectangle[] nextParts = KnitRenderer.Parts(rect.Width, rect.Height, band, radius);
                EnsureSurfaces();
                long bytes = 0;
                for (int i = 0; i < 4; i++)
                {
                    using (Bitmap image = KnitRenderer.BorderPart(rect.Width, rect.Height, band, radius, color, pattern, settings.Stitch * scale, dim, nextParts[i]))
                        surfaces[i].Upload(image, x + nextParts[i].X, y + nextParts[i].Y);
                    bytes += (long)nextParts[i].Width * nextParts[i].Height * 4;
                }
                parts = nextParts; renderKey = key; SurfaceBytes = bytes; RenderCount++;
                renderedAt = DateTime.UtcNow;
                renderedWidth = rect.Width; renderedHeight = rect.Height;
            }
            PlaceParts(x, y);
            anchoredWindow = window; anchoredFrame = rect; anchoredScale = scale; anchoredBand = band; hasAnchor = true;
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ReleaseSurfaces();
        }
    }

    internal sealed class BorderSurface : Form
    {
        private bool shown;
        internal bool IsShown { get { return shown; } }
        internal void MarkShown() { shown = true; }
        internal BorderSurface()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            Text = "Window Sweaters border";
            IntPtr unused = Handle;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return p;
            }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_NCHITTEST) { m.Result = new IntPtr(Native.HTTRANSPARENT); return; }
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = new IntPtr(Native.MA_NOACTIVATE); return; }
            base.WndProc(ref m);
        }
        internal void Conceal()
        {
            if (shown) Native.ShowWindow(Handle, 0);
            shown = false;
        }
        internal bool NeedsPlacement(IntPtr after, int x, int y)
        {
            Native.RECT current; Native.GetWindowRect(Handle, out current);
            return !shown || current.Left != x || current.Top != y || Native.GetWindow(Handle, 3) != after;
        }
        internal void Upload(Bitmap image, int x, int y)
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            IntPtr memory = Native.CreateCompatibleDC(screen);
            IntPtr bitmap = IntPtr.Zero, previous = IntPtr.Zero;
            try
            {
                if (memory == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                bitmap = image.GetHbitmap(Color.FromArgb(0));
                previous = Native.SelectObject(memory, bitmap);
                Native.POINT location = new Native.POINT(x, y), origin = new Native.POINT(0, 0);
                Native.SIZE size = new Native.SIZE(image.Width, image.Height);
                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION { SourceConstantAlpha = 255, AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screen, ref location, ref size, memory, ref origin, 0, ref blend, 2))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                if (previous != IntPtr.Zero && previous != new IntPtr(-1)) Native.SelectObject(memory, previous);
                if (bitmap != IntPtr.Zero) Native.DeleteObject(bitmap);
                if (memory != IntPtr.Zero) Native.DeleteDC(memory);
                if (screen != IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }
}
