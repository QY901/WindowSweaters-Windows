# Window Sweaters for Windows

![Window Sweaters 预览](assets/themes-preview.png)

![十款针织花纹](assets/patterns.png)

给 Windows 桌面窗口套上针织毛衣边框。灵感来自 [saragordic/window-sweaters](https://github.com/saragordic/window-sweaters)，使用 C#、Win32 与 GDI+ 实现。

[English](README.en.md) · [在线预览](https://qy901.github.io/WindowSweaters-Windows/) · v0.1.0 · GPL-3.0

## 下载与使用

1. 前往 [Releases](https://github.com/QY901/WindowSweaters-Windows/releases) 下载 `WindowSweaters-Windows-v0.1.0-win-portable.zip`，解压后双击 `WindowSweaters.exe` 即可运行（支持 Windows 10 / 11，需 .NET Framework 4.8，免安装）。
2. 启动后默认对普通桌面窗口生效；在 **「应用与配色」** 中取消勾选可为指定应用关闭边框，也可为单个应用定制配色、花纹和边框宽度。
3. 内置 **10 款针织花纹**（含**圣诞款**与**中国风款**，节日图案推荐 `32px` 边框、`4px` 针脚），界面支持**简体中文 / English** 切换。
4. 关闭设置面板后程序会留在系统托盘：双击图标唤回面板，右键可快速切换花纹或开关当前窗口。
5. 按 **`Ctrl + Alt + S`** 可随时暂停或恢复全部边框；窗口最大化、全屏时会自动隐藏。

## 配置与命令行

配置默认保存在 `%LOCALAPPDATA%\WindowSweatersWindows\`，`presets/` 目录下附带了几套预设可直接导入。在 `WindowSweaters.exe` 同目录新建空文件 `portable.flag` 即可开启便携模式（配置改为保存在程序旁的 `data/` 目录）。

```powershell
.\WindowSweaters.exe --background                 # 后台静默启动到托盘
.\WindowSweaters.exe --pause                      # 暂停 / 恢复运行中的实例
.\WindowSweaters.exe --quit                       # 退出运行中的实例
.\WindowSweaters.exe --portable                   # 便携模式（配置存放在 data/）
.\WindowSweaters.exe --data-dir "D:\SweaterData"  # 指定配置目录
```

## 从源码构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1    # 编译到 portable/
powershell -NoProfile -ExecutionPolicy Bypass -File .\package.ps1  # 打包发行版到 dist/
```

如需添加到开始菜单，可在构建后运行 `install-user.ps1`；卸载时先退出程序再运行 `uninstall-user.ps1`。

## 开源协议

本项目为独立编写的 Windows 实现，不包含原版 macOS 代码。基于 **GNU GPL v3** 开源，详见 [LICENSE](LICENSE) 与 [NOTICE.md](NOTICE.md)。
