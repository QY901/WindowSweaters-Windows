using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Linq;
using System.Text.RegularExpressions;

namespace WindowSweaters
{
    [DataContract]
    public sealed class AppRule
    {
        [DataMember] public string App;
        [DataMember(EmitDefaultValue = false)] public bool? Enabled;
        [DataMember(EmitDefaultValue = false)] public string ColorHex;
        [DataMember(EmitDefaultValue = false)] public string Pattern;
        [DataMember(EmitDefaultValue = false)] public int Width;
        public override string ToString() { return App; }
    }

    [DataContract]
    public sealed class Preferences
    {
        internal static readonly string[] Patterns = { "ByApp", "Zigzag", "Diamonds", "Checks", "Plain", "Hearts", "Snowflakes", "Stripes", "Christmas", "Chinese" };
        private static readonly string[] PatternKeys = { "按应用搭配", "奶油锯齿", "菱形提花", "格纹", "素色针织", "爱心提花", "雪花提花", "条纹", "圣诞款", "中国风款" };
        internal static string[] PatternNames { get { return PatternKeys.Select(L.T).ToArray(); } }
        [DataMember] public int Version = 2;
        [DataMember] public string Language = "zh-CN";
        [DataMember] public int Width = 24;
        [DataMember] public int Stitch = 6;
        [DataMember] public string Pattern = "ByApp";
        [DataMember] public bool ActiveOnly;
        [DataMember] public bool DimInactive = true;
        [DataMember] public List<string> Excluded = new List<string>();
        [DataMember] public bool DefaultEnabled = true;
        [DataMember] public bool HideWhileResizing;
        [DataMember] public bool PauseOnFullscreen = true;
        [DataMember] public bool HotkeyEnabled = true;
        [DataMember] public bool BatterySaver = true;
        [DataMember] public string Performance = "Balanced";
        [DataMember] public List<AppRule> Rules = new List<AppRule>();
        internal static string OverrideFolder;
        internal static string LoadNotice;
        internal static string Folder { get { return OverrideFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowSweatersWindows"); } }
        internal static string FileName { get { return Path.Combine(Folder, "settings.json"); } }
        [OnDeserializing] private void Defaults(StreamingContext context)
        {
            Width = 24; Stitch = 6; Pattern = "ByApp"; DimInactive = true;
            Language = "zh-CN";
            DefaultEnabled = PauseOnFullscreen = HotkeyEnabled = BatterySaver = true;
            HideWhileResizing = false;
            Performance = "Balanced";
        }
        internal static string AppKey(string name)
        {
            string key = Path.GetFileName((name ?? "").Trim()).ToLowerInvariant();
            return key.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? key.Substring(0, key.Length - 4) : key;
        }
        internal void Normalize()
        {
            Width = Math.Max(10, Math.Min(40, Width));
            Stitch = Math.Max(4, Math.Min(10, Stitch));
            if (Array.IndexOf(Patterns, Pattern) < 0) Pattern = "ByApp";
            if (Excluded == null) Excluded = new List<string>();
            Excluded = Excluded.Where(x => !String.IsNullOrWhiteSpace(x)).Select(AppKey).Distinct(StringComparer.OrdinalIgnoreCase).Take(512).ToList();
            if (Rules == null) Rules = new List<AppRule>();
            Rules = Rules.Where(x => x != null && !String.IsNullOrWhiteSpace(x.App)).Take(512).ToList();
            foreach (AppRule rule in Rules)
            {
                rule.App = AppKey(rule.App);
                if (rule.Width != 0) rule.Width = Math.Max(10, Math.Min(40, rule.Width));
                if (Array.IndexOf(Patterns, rule.Pattern) < 0) rule.Pattern = null;
                if (rule.ColorHex != null && !Regex.IsMatch(rule.ColorHex, "^#[0-9a-fA-F]{6}$")) rule.ColorHex = null;
            }
            Rules = Rules.GroupBy(x => x.App, StringComparer.OrdinalIgnoreCase).Select(x => x.Last()).ToList();
            if (Performance != "Balanced" && Performance != "Smooth" && Performance != "Eco") Performance = "Balanced";
            if (Language != "en" && Language != "zh-CN") Language = "zh-CN";
            Version = 2;
        }
        internal static Preferences Read(string path)
        {
            if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException(L.T("配置文件超过 1 MB。"));
            using (FileStream file = File.OpenRead(path))
            {
                Preferences value = (Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(file);
                if (value == null) throw new InvalidDataException(L.T("配置内容为空。"));
                if (value.Version > 2) throw new InvalidDataException(L.T("此配置来自更新版本，请先更新程序。"));
                value.Normalize();
                return value;
            }
        }
        internal static Preferences Load()
        {
            LoadNotice = null;
            if (!File.Exists(FileName)) return new Preferences();
            try { return Read(FileName); }
            catch (Exception error)
            {
                try
                {
                    string corrupt = FileName + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                    File.Copy(FileName, corrupt, false);
                    if (File.Exists(FileName + ".bak"))
                    {
                        Preferences recovered = Read(FileName + ".bak");
                        LoadNotice = "配置损坏，已从备份恢复；原文件已保留。";
                        return recovered;
                    }
                }
                catch { }
                LoadNotice = "配置无法读取，已使用默认设置。";
                AppLog.Write("settings", error);
                return new Preferences();
            }
        }
        internal void Write(string path)
        {
            Normalize();
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream file = File.Create(temp)) new DataContractJsonSerializer(typeof(Preferences)).WriteObject(file, this);
                if (File.Exists(path))
                {
                    bool valid = true;
                    if (String.Equals(Path.GetFullPath(path), Path.GetFullPath(FileName), StringComparison.OrdinalIgnoreCase))
                    {
                        try { Read(path); } catch { valid = false; }
                    }
                    File.Replace(temp, path, valid ? path + ".bak" : null);
                }
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        internal bool Save(out string error)
        {
            try { Directory.CreateDirectory(Folder); Write(FileName); error = null; return true; }
            catch (Exception ex) { error = ex.Message; return false; }
        }
        internal AppRule Rule(string name, bool create = false)
        {
            string key = AppKey(name);
            AppRule result = Rules.Find(x => String.Equals(x.App, key, StringComparison.OrdinalIgnoreCase));
            if (result == null && create) { result = new AppRule { App = key }; Rules.Add(result); }
            return result;
        }
        internal bool IsExcluded(string name)
        {
            if (Excluded.Exists(x => String.Equals(x, name, StringComparison.OrdinalIgnoreCase))) return true;
            AppRule rule = Rule(name);
            return !(rule != null && rule.Enabled.HasValue ? rule.Enabled.Value : DefaultEnabled);
        }
        internal void SetEnabled(string name, bool enabled)
        {
            Excluded.RemoveAll(x => String.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            Rule(name, true).Enabled = enabled;
        }
        internal int WidthFor(string name) { AppRule rule = Rule(name); return rule != null && rule.Width > 0 ? rule.Width : Width; }
        internal string PatternFor(string name) { AppRule rule = Rule(name); return KnitRenderer.PatternFor(rule != null && rule.Pattern != null ? rule.Pattern : Pattern, name); }
        internal Color ColorFor(string name, string path)
        {
            AppRule rule = Rule(name);
            if (rule != null && rule.ColorHex != null) return ColorTranslator.FromHtml(rule.ColorHex);
            return AutomaticColorFor(name, path);
        }
        internal Color AutomaticColorFor(string name, string path)
        {
            string pattern = PatternFor(name);
            return SeasonalThemes.IsTheme(pattern) ? SeasonalThemes.BaseColor(pattern) : AppColors.Get(name, path);
        }
        internal void CopyFrom(Preferences other)
        {
            Width = other.Width; Stitch = other.Stitch; Pattern = other.Pattern; ActiveOnly = other.ActiveOnly; Language = other.Language;
            DimInactive = other.DimInactive; DefaultEnabled = other.DefaultEnabled; HideWhileResizing = other.HideWhileResizing;
            PauseOnFullscreen = other.PauseOnFullscreen; HotkeyEnabled = other.HotkeyEnabled; BatterySaver = other.BatterySaver;
            Performance = other.Performance; Excluded = other.Excluded.ToList();
            Rules = other.Rules.Select(r => new AppRule { App = r.App, Enabled = r.Enabled, ColorHex = r.ColorHex, Width = r.Width, Pattern = r.Pattern }).ToList();
            Normalize();
        }
    }

    internal static class AppColors
    {
        private static readonly Dictionary<string, Color> Cache = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> Known = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "code", 0x487FAD }, { "cursor", 0x7B927B }, { "chrome", 0xC9A663 },
            { "msedge", 0x3E9894 }, { "firefox", 0xC97C55 }, { "notepad", 0x729BA0 },
            { "explorer", 0xC8A05A }, { "windowsterminal", 0x567D69 }, { "powershell", 0x567EAD },
            { "winword", 0x547EA4 }, { "excel", 0x52836C }, { "powerpnt", 0xBE775D },
            { "outlook", 0x5D8DAA }, { "spotify", 0x638C65 }, { "discord", 0x8C82AE },
            { "slack", 0xA36B8A }, { "claude", 0xC58364 }, { "chatgpt", 0x5E9384 },
            { "codex", 0x5B8983 }, { "notion", 0x9F9989 }, { "figma", 0xAB7790 },
            { "photoshop", 0x52738E }, { "illustrator", 0xB88A51 }, { "afterfx", 0x8B7CAB },
            { "adobe premiere pro", 0x8F75A3 }, { "zoom", 0x688BB0 }, { "ms-teams", 0x8A7CA8 },
            { "teams", 0x8A7CA8 }, { "telegram", 0x6A9EAF }, { "whatsapp", 0x71986C },
            { "wechat", 0x7E9D67 }, { "weixin", 0x7E9D67 }, { "qq", 0x7B98AE },
            { "obs64", 0x797B84 }, { "steam", 0x667A93 }, { "vlc", 0xBF9565 },
            { "obsidian", 0x9483AE }, { "typora", 0xADA28F }, { "devenv", 0x8B79A2 },
            { "sublime_text", 0xBA9465 }, { "gitkraken", 0x668C86 }, { "wezterm-gui", 0x8F78A4 }
        };
        internal static uint Hash(string text)
        {
            uint h = 2166136261;
            foreach (char c in text.ToLowerInvariant()) h = unchecked((h ^ c) * 16777619);
            return h;
        }
        internal static Color Get(string name, string path)
        {
            Color result;
            if (Cache.TryGetValue(name, out result)) return result;
            int rgb;
            if (Known.TryGetValue(name, out rgb)) result = Color.FromArgb(255, Color.FromArgb(rgb));
            else
            {
                Color[] yarn = { Color.FromArgb(150, 106, 125), Color.FromArgb(91, 137, 123), Color.FromArgb(184, 125, 86), Color.FromArgb(112, 132, 164), Color.FromArgb(159, 146, 100) };
                result = yarn[Hash(name) % yarn.Length];
                try
                {
                    using (Icon icon = Icon.ExtractAssociatedIcon(path))
                    using (Bitmap bitmap = icon.ToBitmap())
                    {
                        double r = 0, g = 0, b = 0, weight = 0;
                        for (int y = 0; y < bitmap.Height; y += 2)
                        for (int x = 0; x < bitmap.Width; x += 2)
                        {
                            Color pixel = bitmap.GetPixel(x, y);
                            if (pixel.A < 180 || pixel.GetBrightness() < .12 || pixel.GetBrightness() > .9) continue;
                            double w = .1 + pixel.GetSaturation() * pixel.GetSaturation();
                            r += pixel.R * w; g += pixel.G * w; b += pixel.B * w; weight += w;
                        }
                        if (weight > 1) result = Color.FromArgb((int)(r / weight * .78 + 36), (int)(g / weight * .78 + 32), (int)(b / weight * .78 + 28));
                    }
                }
                catch { }
            }
            if (Cache.Count >= 128) Cache.Clear();
            Cache[name] = result;
            return result;
        }
    }
}
