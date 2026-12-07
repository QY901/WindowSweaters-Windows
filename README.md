# Window Sweaters for Windows

![Window Sweaters 预览](assets/themes-preview.png)

![十款针织花纹](assets/patterns.png)

给 Windows 桌面窗口穿上细腻温暖的针织毛衣。致敬 [saragordic/window-sweaters](https://github.com/saragordic/window-sweaters) 的开源 Windows 实现，基于 C#、Win32 / DWM 与 GDI+ 打造。

[English](README.en.md) · [展示页](https://qy901.github.io/WindowSweaters-Windows/) · 当前版本 **0.1.0** · GNU GPL v3

---

## 快速上手

1. 前往 [Releases](https://github.com/QY901/WindowSweaters-Windows/releases) 下载 `WindowSweaters-Windows-v0.1.0-win-portable.zip`，完整解压后双击 `WindowSweaters.exe` 即可运行（支持 Windows 10 / 11，需 .NET Framework 4.8，免安装、免管理员权限）。
2. 所有普通桌面窗口默认开启毛衣边框；在 **「应用与配色」** 取消勾选即可为指定应用脱下边框，设置会自动记住。
3. 提供 **10 款针织花纹**（含**圣诞款**与**中国风款**，节日图案推荐搭配 `32px` 边框、`4px` 针脚），支持**简体中文 / English** 即时切换，也可为单个应用定制专属配色、花纹与边框宽度。
4. 关闭控制面板后程序会留在系统托盘运行；双击毛线球图标或再次启动程序即可唤回面板，右键托盘菜单可快速切换花纹或控制当前焦点窗口。
5. 按 **`Ctrl + Alt + S`** 一键暂停 / 恢复全部边框；窗口最大化或全屏时会自动隐藏边框，恢复后重新出现。


---

## 为什么选择它（0.1.0 性能与体验）

- **按需创建、低占用的四条分层画布**：只在需要时创建窗口四边画布；当应用关闭装饰、最小化、最大化、全屏或暂停时自动释放分层窗口与位图资源。
- **有界纹理缓存**：最多缓存 48 张针织纹理并严格控制在 2 MiB 像素预算内，超大纹理用完即释。
- **丝滑拖动与缩放**：纯拖动直接复用现有纹理并立即跟随；缩放窗口时保持花纹可见（约 30 次/秒节流重绘），也可在设置中开启“缩放窗口时暂隐边框”减少重绘。
- **干净独立**：不连接网络、不注入第三方 DLL；验证程序与正式主程序完全分离，发行包不携带任何本机日志或临时文件。

---

## 配置与命令行

默认配置保存在 `%LOCALAPPDATA%\WindowSweatersWindows\`，修改即时生效并自动保留上一份有效备份（`settings.json.bak`）。你也可以使用源码包 `presets/` 中的五套现成预设一键导入。

```powershell
.\WindowSweaters.exe --background                 # 后台静默启动到托盘
.\WindowSweaters.exe --pause                      # 切换运行中实例的暂停状态
.\WindowSweaters.exe --quit                       # 安全退出运行中实例
.\WindowSweaters.exe --portable                   # 将配置保存在 EXE 旁的 data/ 目录
.\WindowSweaters.exe --data-dir "D:\SweaterData"  # 指定独立配置目录
```

在 EXE 同目录新建空文件 `portable.flag` 即可持续使用便携模式。若系统提示“当前处于受限权限环境”，请退出后将压缩包解压到“文档”等普通用户文件夹再运行。

---

## 从源码构建与打包

克隆仓库或下载源码包后，在根目录运行 PowerShell：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1    # 编译正式程序至 portable/
powershell -NoProfile -ExecutionPolicy Bypass -File .\verify.ps1   # 运行 45 项桌面回归验证
powershell -NoProfile -ExecutionPolicy Bypass -File .\package.ps1  # 生成发行包至 dist/
```

如需写入开始菜单快捷方式，可在构建后运行 `install-user.ps1`；卸载时先退出程序，再运行安装目录下的 `uninstall-user.ps1`（默认保留个人配置）。

---

## 已知边界与开源许可

- Windows 窗口位置事件为异步投递，高速拖动时无法保证与桌面合成器逐帧同步；最大化与全屏自动隐藏属于预期行为，最多同时跟踪 64 个普通桌面窗口。
- 混合 DPI 多屏、远程桌面、ARM64、管理员权限窗口及特殊无边框应用仍在持续完善中。
- 本项目为独立实现的 Windows 适配版本，不包含原版 macOS 代码或全部定制图案。遵循 **GNU GPL v3** 开源协议，详见 [LICENSE](LICENSE) 与 [NOTICE.md](NOTICE.md)。

Windows adaptation by QY901 · First public release: 2026-12-07. Upstream attribution: Sara Gordic / Window Sweaters and Felix Kratz / JankyBorders. See [NOTICE.md](NOTICE.md).
