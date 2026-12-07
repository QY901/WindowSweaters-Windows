# Window Sweaters for Windows

![Window Sweaters Preview](assets/themes-preview.png)

![Patterns](assets/patterns.png)

Dress your Windows desktop windows in cozy, real-time knitted borders. An unofficial Windows adaptation inspired by [saragordic/window-sweaters](https://github.com/saragordic/window-sweaters), built natively with C#, Win32 / DWM, and GDI+.

[简体中文](README.md) · [Showcase](https://qy901.github.io/WindowSweaters-Windows/) · Version **0.1.0** · GNU GPL v3

---

## Quick Start

1. Download `WindowSweaters-Windows-v0.1.0-win-portable.zip` from [Releases](https://github.com/QY901/WindowSweaters-Windows/releases), extract the full archive, and double-click `WindowSweaters.exe` (requires Windows 10 / 11 and .NET Framework 4.8; no installer or admin rights needed).
2. Standard desktop windows receive knitted borders by default. Uncheck any app under **Apps & colors** to opt out—your choices persist across restarts.
3. Pick from **10 knitted patterns**, including **Christmas** and **Chinese style** (recommended at `32px` border width and `4px` stitch size). Switch seamlessly between **English / 简体中文**, or customize per-app colors, patterns, and widths.
4. Closing the settings window keeps Window Sweaters running quietly in the system tray. Double-click the yarn icon to reopen, or right-click to switch patterns and toggle the active window on the fly.
5. Press **`Ctrl + Alt + S`** anytime to pause or resume all borders. Maximized and fullscreen windows automatically hide their borders until restored.


---

## Highlights in 0.1.0

- **On-Demand Four-Strip Rendering**: Layered border strips are created only when needed and automatically released when an app is disabled, minimized, maximized, fullscreen, or paused.
- **Bounded Texture Cache**: Capped at 48 tiles and a 2 MiB pixel budget; oversized textures are discarded immediately after use.
- **Responsive Drag & Resize**: Dragging reuses cached textures for immediate following; resizing keeps borders visible by default (~30 Hz throttled redraws), with an optional "Hide borders while resizing" toggle to reduce redraws.
- **Local Rendering**: Makes no network requests and performs no DLL injection. Verification tools are kept separate from the shipping binary.

---

## Configuration & CLI

Settings are saved automatically in `%LOCALAPPDATA%\WindowSweatersWindows\` with a rolling valid backup (`settings.json.bak`). Ready-to-import presets are available under `presets/` in the source archive.

```powershell
.\WindowSweaters.exe --background                 # Start silently in the system tray
.\WindowSweaters.exe --pause                      # Toggle pause on the running instance
.\WindowSweaters.exe --quit                       # Exit cleanly
.\WindowSweaters.exe --portable                   # Store settings beside the EXE in data/
.\WindowSweaters.exe --data-dir "D:\SweaterData"  # Use a custom profile directory
```

Create an empty `portable.flag` file beside `WindowSweaters.exe` to stay in portable mode permanently. If the app warns about limited permissions, exit and extract the archive into a standard user folder such as `Documents`.

---

## Build & Package from Source

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1    # Compile production binary to portable/
powershell -NoProfile -ExecutionPolicy Bypass -File .\verify.ps1   # Run 45 desktop verification checks
powershell -NoProfile -ExecutionPolicy Bypass -File .\package.ps1  # Build release ZIPs in dist/
```

Run `install-user.ps1` after building to add a Start Menu shortcut, or `uninstall-user.ps1` (after exiting the app) to remove it while keeping your settings.

Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\render-assets.ps1` to regenerate the promotional images in `obj/asset-preview/`. Window contents are illustrative; knitted borders use the application's actual renderer.

---

## Scope & License

- Win32 window position events are delivered asynchronously, so frame-locked compositor sync during rapid drags is not guaranteed. Up to 64 standard desktop windows are tracked simultaneously.
- Mixed-DPI multi-monitor setups, RDP, ARM64, elevated apps, and unusual borderless windows continue to receive broader testing.
- Independent Windows adaptation without macOS upstream code or the full macOS pattern catalogue. Licensed under **GNU GPL v3**—see [LICENSE](LICENSE) and [NOTICE.md](NOTICE.md).

Windows adaptation by QY901 · First public release: 2026-12-07. Upstream attribution: Sara Gordic / Window Sweaters and Felix Kratz / JankyBorders. See [NOTICE.md](NOTICE.md).
