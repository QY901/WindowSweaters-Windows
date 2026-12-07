using System;
using System.Collections.Generic;
using System.Linq;

namespace WindowSweaters
{
    internal static class L
    {
        internal static string Language = "zh-CN";
        private static readonly Dictionary<string, string> English = new Dictionary<string, string> {
            { "当前处于受限权限环境，可能无法识别窗口或保存配置。请退出后解压到“文档”等普通目录再运行。", "Running with limited permissions; window detection or saving may fail. Extract to Documents and relaunch." },
            { "重新识别", "Rescan" }, { "已重新扫描：发现 {0} 个窗口", "Rescanned: {0} windows found" }, { "窗口识别失败：", "Window discovery failed: " },
            { "Window Sweaters · 给窗口穿件毛衣", "Window Sweaters · Knitted window borders" },
            { "给窗口穿件毛衣", "Sweaters for your windows" },
            { "圣诞快乐", "Merry Christmas" }, { "灯火可亲", "Lantern light" }, { "语言", "Language" },
            { "让桌面，暖一点。", "A warmer desktop." }, { "一针一线，都是温度。", "Crafted stitch by stitch." },
            { "暂停效果", "Pause" }, { "继续效果", "Resume" },
            { "外观与花纹", "Appearance" }, { "应用与配色", "Apps & colors" }, { "运行与设置", "Settings" },
            { "花纹", "Pattern" }, { "边框宽度", "Border width" }, { "针脚大小", "Stitch size" },
            { "圣诞款", "Christmas" }, { "中国风款", "Chinese style" },
            { "按应用搭配", "Match each app" }, { "奶油锯齿", "Zigzag" }, { "菱形提花", "Diamonds" },
            { "格纹", "Checks" }, { "素色针织", "Plain knit" }, { "爱心提花", "Hearts" }, { "雪花提花", "Snowflakes" }, { "条纹", "Stripes" },
            { "仅装饰当前焦点窗口", "Active window only" }, { "淡化后台窗口", "Dim background windows" },
            { "小贴士：圣诞款与中国风款建议搭配 32px 边框、4px 针脚。\n独立应用规则优先于全局设置；窗口最大化或全屏时会自动隐藏边框。", "Tip: Christmas & Chinese style look best at 32px border and 4px stitch.\nApp rules override global settings; borders hide when maximized or fullscreen." },
            { "搜索应用进程名", "Search app process names" }, { "新窗口默认穿毛衣", "Enable for new apps" },
            { "全部开启", "Enable all" }, { "全部关闭", "Disable all" }, { "添加", "Add" },
            { "输入进程名过滤；勾选即可开启边框", "Filter by process; check to enable borders" },
            { "选择左侧应用，定制专属毛衣", "Select an app to customize" }, { "启用边框", "Enable border" },
            { "应用颜色 #RRGGBB", "App color #RRGGBB" }, { "选色", "Pick color" },
            { "边框颜色（留空则自动提取应用配色）", "Border color (blank = auto from app icon)" }, { "跟随全局花纹", "Use global pattern" },
            { "宽度", "Width" }, { "0 = 跟随全局", "0 = global" },
            { "应用此规则", "Apply rule" }, { "恢复应用默认", "Reset app" },
            { "均衡 · 推荐", "Balanced · recommended" }, { "流畅 · 更快跟随", "Smooth · faster updates" }, { "节能 · 降低更新频率", "Eco · fewer updates" },
            { "性能模式", "Performance" }, { "缩放窗口时暂隐边框", "Hide borders while resizing" },
            { "全屏时自动隐藏所有边框", "Hide borders in fullscreen" },
            { "电池供电时自动省电", "Power saver on battery" },
            { "启用全局暂停快捷键 (Ctrl + Alt + S)", "Global pause shortcut (Ctrl + Alt + S)" },
            { "开机登录时自动启动", "Launch at Windows sign-in" },
            { "已开启登录后自动运行", "Sign-in startup enabled" }, { "已关闭自动运行", "Sign-in startup disabled" },
            { "导出配置", "Export config" }, { "导入配置", "Import config" }, { "恢复默认", "Reset defaults" },
            { "设置目录", "Config folder" }, { "导出诊断", "Export diagnostics" },
            { "WINDOW SWEATERS 0.1.0 · Windows 10 / 11 · GPL-3.0\n致敬 saragordic/window-sweaters 的开源 Windows 实现", "WINDOW SWEATERS 0.1.0 · Windows 10 / 11 · GPL-3.0\nUnofficial Windows adaptation inspired by saragordic/window-sweaters" },
            { "添加应用规则", "Add an app rule" }, { "输入进程名，例如 code.exe 或 chrome", "Process name, e.g. code.exe or chrome" },
            { "请输入有效的进程名称。", "Enter a valid process name." }, { "添加规则", "Add rule" },
            { "颜色格式应为 #RRGGBB，例如 #638F77。", "Use #RRGGBB, for example #638F77." },
            { "宽度请输入 0（跟随全局）或 10–40。", "Enter 0 for global width, or 10–40." },
            { "JSON 配置|*.json", "JSON configuration|*.json" }, { "文本|*.txt", "Text files|*.txt" },
            { "配置已导出", "Configuration exported" },
            { "用此配置替换当前外观、应用规则及语言？自动启动选项保持不变。", "Replace appearance, app rules and language with this configuration? Sign-in startup stays unchanged." },
            { "配置导入失败：", "Could not import configuration: " },
            { "恢复默认外观并清除应用规则？自动启动选项保持不变。", "Reset appearance and app rules? Language and sign-in startup stay unchanged." },
            { "诊断信息已导出", "Diagnostics exported" },
            { "修改自动保存 · 关闭窗口后将在托盘后台运行", "Auto-saved · keeps running in the system tray" },
            { "已暂停", "Paused" }, { "全屏中 · 已收起", "Hidden for fullscreen" }, { "编织中", "Knitting" }, { " 个窗口", " windows" },
            { "{0} 个窗口 · 边框画布约 {1:F1} MB · 纹理缓存 {2}/48 · 错误 {3}", "{0} windows · border surfaces ~{1:F1} MB · cached tiles {2}/48 · errors {3}" },
            { "样式已更新 · 正在保存", "Style updated · saving..." },
            { "设置已保存 · 关闭窗口后将在托盘后台运行", "Saved · keeps running in the system tray" },
            { "设置保存失败：", "Could not save settings: " },
            { "每个窗口，都有专属配色。", "Tailored colors for every window." }, { "细腻针织 · 鼠标穿透 · 丝滑跟随", "Knitted · click-through · smooth tracking" },
            { "把圣诞树与雪花，织进冬日桌面。", "Winter trees and snowflakes on your screen." },
            { "朱红映鎏金，一针一线皆是喜气。", "Cinnabar, gold lanterns & classic fretwork." },
            { "打开控制面板", "Open settings" }, { "暂停毛衣效果", "Pause borders" },
            { "打开设置目录", "Open config folder" }, { "退出 Window Sweaters", "Quit Window Sweaters" },
            { "切换花纹", "Pattern" }, { "切换当前窗口毛衣", "Toggle active window" }, { "应用此规则 *", "Apply rule *" },
            { "设置保存失败", "Could not save settings" },
            { "Window Sweaters · 双击打开面板", "Window Sweaters · Double-click for settings" },
            { "Window Sweaters · 已暂停", "Window Sweaters · Paused" },
            { "Window Sweaters · 全屏中，已收起", "Window Sweaters · Hidden for fullscreen" },
            { "未启用", "Not enabled" }, { "快捷键已关闭", "Shortcut disabled" },
            { "Ctrl + Alt + S · 暂停 / 继续", "Ctrl + Alt + S · Pause / resume" },
            { "Ctrl + Alt + S 已被其他程序占用，可使用托盘菜单", "Ctrl + Alt + S is in use by another app; use the tray menu" },
            { "配置文件超过 1 MB。", "Configuration exceeds 1 MB." }, { "配置内容为空。", "Configuration is empty." },
            { "此配置来自更新版本，请先更新程序。", "This configuration requires a newer version of the app." },
            { "配置损坏，已从备份恢复；原文件已保留。", "Configuration restored from backup; the damaged file was preserved." },
            { "配置无法读取，已使用默认设置。", "Could not read configuration; using defaults." },
            { "Window Sweaters\n\n临时测试窗口 · 测试结束后自动关闭", "Window Sweaters\n\nTemporary verification window" }
        };
        internal static string T(string key)
        {
            if (key == null) return null;
            string value;
            return Language == "en" && English.TryGetValue(key, out value) ? value : key;
        }
        internal static string Source(string text)
        {
            foreach (KeyValuePair<string, string> pair in English) if (pair.Value == text) return pair.Key;
            return text;
        }
    }
}
