# Changelog

## 0.1.0 · 2026-12-07

First public Windows release. Internal prototype versions are consolidated into 0.1.0.

- Native C# / Win32 / DWM / GDI+ knitted borders for Windows 10 / 11.
- Ten patterns, including Christmas and Chinese style; English and Simplified Chinese UI.
- Standard windows enabled by default, with persistent per-app opt-out and custom colors.
- Event-driven dragging reuses visible border surfaces; live resizing keeps patterns visible by default.
- Four narrow layered surfaces, lazy allocation/release, and a bounded 48-tile / 2 MiB pixel cache.
- System tray, global pause hotkey, automatic icon colors, presets and portable settings.
- Separate desktop verification runner with 45 regression checks; clean source and portable archives.
- GPL-3.0 license and upstream attribution; bilingual static showcase and Windows build workflow.

Known limits: asynchronous Win32 events cannot guarantee frame-by-frame compositor synchronization.
Mixed-DPI displays, RDP, ARM64 and elevated or unusual windows need further testing.