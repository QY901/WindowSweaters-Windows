# Window Sweaters for Windows

![Window Sweaters Preview](assets/themes-preview.png)

![Patterns](assets/patterns.png)

Knitted sweater borders for Windows desktop windows. Inspired by [saragordic/window-sweaters](https://github.com/saragordic/window-sweaters), built with C#, Win32, and GDI+.

[简体中文](README.md) · [Online Preview](https://qy901.github.io/WindowSweaters-Windows/) · v0.1.0 · GPL-3.0

## Quick Start

1. Download `WindowSweaters-Windows-v0.1.0-win-portable.zip` from [Releases](https://github.com/QY901/WindowSweaters-Windows/releases), extract it, and run `WindowSweaters.exe` (Windows 10 / 11, .NET Framework 4.8, no installer required).
2. Standard windows get borders by default. Uncheck any app under **Apps & colors** to opt out, or customize colors, patterns, and border widths per app.
3. Includes **10 knitted patterns**, including **Christmas** and **Chinese style** (`32px` border width and `4px` stitch size work best for these two), with **English / 简体中文** UI switching.
4. Closing the settings window minimizes the app to the system tray. Double-click the icon to reopen, or right-click to switch patterns and toggle the active window.
5. Press **`Ctrl + Alt + S`** to pause or resume all borders. Borders hide automatically when a window is maximized or fullscreen.

## Configuration & CLI

Settings are saved in `%LOCALAPPDATA%\WindowSweatersWindows\`. Ready-to-import presets are in `presets/`. Create an empty `portable.flag` file next to `WindowSweaters.exe` to store settings locally in `data/`.

```powershell
.\WindowSweaters.exe --background                 # Start silently in the tray
.\WindowSweaters.exe --pause                      # Toggle pause on the running instance
.\WindowSweaters.exe --quit                       # Exit the running instance
.\WindowSweaters.exe --portable                   # Store settings beside the EXE in data/
.\WindowSweaters.exe --data-dir "D:\SweaterData"  # Use a custom config directory
```

## Build from Source

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1    # Build to portable/
powershell -NoProfile -ExecutionPolicy Bypass -File .\package.ps1  # Package ZIPs to dist/
```

Run `install-user.ps1` after building to add a Start Menu shortcut, or `uninstall-user.ps1` (after exiting the app) to remove it.

## License

Independent Windows implementation without macOS upstream code. Licensed under **GNU GPL v3** — see [LICENSE](LICENSE) and [NOTICE.md](NOTICE.md).
