using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace WindowSweaters
{
    internal sealed class SettingsForm : Form
    {
        private readonly WindowManager manager;
        private readonly Preferences settings;
        private readonly Action togglePause;
        private readonly Func<string> hotkeyStatus;
        private readonly PreviewPanel preview;
        private readonly Timer saveTimer = new Timer(), refreshTimer = new Timer();
        private Label status, live, appTitle, colorChip, metrics, keyStatus, accessNotice;
        private Button pauseButton, applyRuleButton;
        private ComboBox pattern, performance, appPattern, language;
        private readonly Dictionary<Control, string> textKeys = new Dictionary<Control, string>();
        private readonly Dictionary<Control, string> accessibleKeys = new Dictionary<Control, string>();
        private readonly Dictionary<ComboBox, string[]> comboKeys = new Dictionary<ComboBox, string[]>();
        private string displayedLanguage;
        private TrackBar width, stitch;
        private Label widthText, stitchText;
        private CheckBox active, dim, hideResize, fullscreen, hotkey, battery, startup, defaultEnabled, appEnabled;
        private CheckedListBox apps;
        private TextBox search, appColor;
        private NumericUpDown appWidth;
        private bool loading, applying, pendingSave, refreshingApps;
        private string selectedApp;
        private readonly TabControl tabs;
        internal int SelectedTab { get { return tabs.SelectedIndex; } set { tabs.SelectedIndex = value; } }

        internal SettingsForm(WindowManager windowManager, Action pause, Func<string> keyInfo = null)
        {
            manager = windowManager; settings = manager.Settings; togglePause = pause;
            hotkeyStatus = keyInfo ?? delegate { return L.T("Ctrl + Alt + S · 暂停 / 继续"); };
            loading = true;
            Text = L.T("Window Sweaters · 给窗口穿件毛衣");
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor = Color.FromArgb(249, 246, 239); ForeColor = Color.FromArgb(48, 59, 52);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(880, 740); MinimumSize = new Size(780, 640);
            StartPosition = FormStartPosition.CenterScreen;
            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 14), ColumnCount = 1, RowCount = 4 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 166));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            Controls.Add(root);
            TableLayoutPanel heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            heading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            TableLayoutPanel words = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            words.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            words.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            words.Controls.Add(new Label { Text = L.T("给窗口穿件毛衣"), Font = new Font(Font.FontFamily, 21, FontStyle.Bold), AutoSize = true, AutoEllipsis = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 2) }, 0, 0);
            live = new Label { AutoSize = true, ForeColor = Color.FromArgb(109, 125, 105), Margin = new Padding(2, 2, 0, 0) };
            words.Controls.Add(live, 0, 1); heading.Controls.Add(words, 0, 0);
            pauseButton = MakeButton(L.T("暂停效果"), delegate { togglePause(); RefreshState(); }); pauseButton.Dock = DockStyle.Top; pauseButton.Height = 36; pauseButton.Margin = new Padding(0, 12, 0, 0);
            heading.Controls.Add(pauseButton, 1, 0); root.Controls.Add(heading, 0, 0);
            preview = new PreviewPanel(settings) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) }; root.Controls.Add(preview, 0, 1);
            tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(18, 8), DrawMode = TabDrawMode.OwnerDrawFixed, SizeMode = TabSizeMode.Fixed, ItemSize = new Size(146, 36) };
            tabs.DrawItem += DrawWarmTab;
            tabs.TabPages.Add(Appearance()); tabs.TabPages.Add(Applications()); tabs.TabPages.Add(SystemPage());
            root.Controls.Add(tabs, 0, 2);
            status = new Label { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0), AutoEllipsis = true, ForeColor = Color.FromArgb(109, 125, 105) };
            root.Controls.Add(status, 0, 3);
            root.SizeChanged += delegate
            {
                bool compact = root.ClientSize.Height < 700;
                root.RowStyles[0].Height = compact ? 84 : 94;
                root.RowStyles[1].Height = compact ? 96 : 166;
            };
            saveTimer.Interval = 450; saveTimer.Tick += delegate { saveTimer.Stop(); Save(); };
            refreshTimer.Interval = 1000; refreshTimer.Tick += delegate { RefreshApps(); RefreshState(); };
            manager.SettingsChanged += ExternalChange;
            Load += delegate { manager.RefreshWindows(); RefreshApps(); RefreshState(); };
            Shown += delegate { FitToScreen(); };
            CaptureTextKeys(this);
            loading = false; Sync(); refreshTimer.Start();
        }
        private void CaptureTextKeys(Control parent)
        {
            if (parent != language && !String.IsNullOrEmpty(parent.AccessibleName)) accessibleKeys[parent] = L.Source(parent.AccessibleName);
            ComboBox combo = parent as ComboBox;
            if (combo != null) comboKeys[combo] = combo.Items.Cast<string>().Select(L.Source).ToArray();
            else if (!(parent is TextBoxBase) && !(parent is NumericUpDown) && parent.Text.Length > 0)
                textKeys[parent] = L.Source(parent.Text);
            foreach (Control child in parent.Controls) CaptureTextKeys(child);
        }
        private void TranslateUi()
        {
            if (displayedLanguage == settings.Language) return;
            L.Language = settings.Language;
            SuspendLayout();
            foreach (KeyValuePair<Control, string> pair in textKeys) pair.Key.Text = L.T(pair.Value);
            foreach (KeyValuePair<Control, string> pair in accessibleKeys) pair.Key.AccessibleName = L.T(pair.Value);
            foreach (KeyValuePair<ComboBox, string[]> pair in comboKeys)
            {
                int selected = pair.Key.SelectedIndex;
                pair.Key.Items.Clear(); pair.Key.Items.AddRange(pair.Value.Select(L.T).ToArray());
                pair.Key.SelectedIndex = selected;
            }
            displayedLanguage = settings.Language; ResumeLayout(true);
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.ApplyCaptionTheme(Handle, BackColor, ForeColor);
        }
        private void DrawWarmTab(object sender, DrawItemEventArgs e)
        {
            TabPage page = tabs.TabPages[e.Index];
            bool selected = tabs.SelectedIndex == e.Index;
            Rectangle rect = e.Bounds;
            using (SolidBrush bg = new SolidBrush(selected ? BackColor : Color.FromArgb(241, 238, 228)))
                e.Graphics.FillRectangle(bg, rect);
            if (selected)
            {
                using (SolidBrush accent = new SolidBrush(Color.FromArgb(37, 74, 61)))
                    e.Graphics.FillRectangle(accent, rect.Left + 14, rect.Bottom - 3, rect.Width - 28, 3);
            }
            using (Font bold = new Font(Font, FontStyle.Bold))
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    page.Text,
                    selected ? bold : Font,
                    rect,
                    selected ? Color.FromArgb(37, 74, 61) : Color.FromArgb(109, 125, 105),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                );
            }
        }
        private static Button MakeButton(string text, Action action)
        {
            Button button = new Button { Text = text, AutoSize = true, Height = 32, FlatStyle = FlatStyle.Flat, Padding = new Padding(10, 2, 10, 2), BackColor = Color.FromArgb(244, 242, 232), Cursor = Cursors.Hand };
            button.FlatAppearance.BorderColor = Color.FromArgb(193, 200, 182);
            button.Click += delegate { action(); }; return button;
        }
        private TabPage Page(string title, out FlowLayoutPanel body)
        {
            TabPage page = new TabPage(title) { BackColor = BackColor, Padding = new Padding(15) };
            body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            FitFlowContents(body);
            page.Controls.Add(body); return page;
        }
        private static void FitFlowContents(FlowLayoutPanel body)
        {
            // Reserve scrollbar space even before it appears, so wrapping remains stable.
            // Avoid changing constraints from inside FlowLayout's active layout pass.
            Action fit = delegate
            {
                int available = Math.Max(100, body.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - body.Padding.Horizontal - 6);
                foreach (Control child in body.Controls)
                {
                    int width = Math.Max(80, available - child.Margin.Horizontal);
                    if (child.AutoSize && !(child is ComboBox)) child.MaximumSize = new Size(width, 0);
                    if (child.Width != width) child.Width = width;
                }
            };
            body.ClientSizeChanged += delegate { fit(); };
            body.ControlAdded += delegate { fit(); };
        }
        private Control Field(string title, Control editor, string note = null)
        {
            int editorHeight = Math.Max(46, Font.Height + 20);
            TableLayoutPanel row = new TableLayoutPanel { Width = 732, Height = editorHeight + (note == null ? 5 : 29), ColumnCount = 2, RowCount = 2, Margin = new Padding(0, 1, 0, 2) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.RowStyles.Add(new RowStyle(SizeType.Absolute, editorHeight)); row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            row.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) }, 0, 0);
            row.Controls.Add(editor, 1, 0); editor.Dock = DockStyle.Fill;
            if (note != null) { row.Controls.Add(new Label { Text = note, AutoSize = true, ForeColor = Color.FromArgb(118, 126, 113) }, 1, 1); }
            return row;
        }
        private ComboBox Combo(string[] values)
        {
            ComboBox box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 320 };
            box.Items.AddRange(values); return box;
        }
        private CheckBox Toggle(string text, Action<bool> setter)
        {
            CheckBox check = new CheckBox { Text = text, AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
            check.CheckedChanged += delegate { if (!loading) { setter(check.Checked); Changed(); } }; return check;
        }
        private Control Slider(string title, int min, int max, out TrackBar bar, out Label value)
        {
            TableLayoutPanel box = new TableLayoutPanel { ColumnCount = 2, RowCount = 1 };
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); box.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            TrackBar slider = new TrackBar { Minimum = min, Maximum = max, Dock = DockStyle.Fill, Height = 32, TickStyle = TickStyle.None, AutoSize = false, Margin = Padding.Empty };
            Label label = new Label { AutoSize = true, Padding = new Padding(6, 0, 0, 0), Margin = new Padding(3, 6, 3, 0) };
            bar = slider; value = label; box.Controls.Add(slider, 0, 0); box.Controls.Add(label, 1, 0);
            slider.ValueChanged += delegate
            {
                label.Text = slider.Value + " px";
                if (!loading) { if (slider == width) settings.Width = slider.Value; else settings.Stitch = slider.Value; Changed(); }
            };
            return Field(title, box);
        }
        private TabPage Appearance()
        {
            FlowLayoutPanel body; TabPage page = Page(L.T("外观与花纹"), out body);
            language = Combo(new[] { "简体中文", "English" }); language.AccessibleName = "Language";
            language.SelectedIndexChanged += delegate
            {
                if (loading || language.SelectedIndex < 0) return;
                settings.Language = language.SelectedIndex == 1 ? "en" : "zh-CN";
                Changed(); Sync();
            };
            body.Controls.Add(Field(L.T("语言"), language));
            pattern = Combo(Preferences.PatternNames);
            pattern.AccessibleName = L.T("花纹"); pattern.Name = "GlobalPattern";
            pattern.SelectedIndexChanged += delegate { if (!loading && pattern.SelectedIndex >= 0) { settings.Pattern = Preferences.Patterns[pattern.SelectedIndex]; Changed(); } };
            body.Controls.Add(Field(L.T("花纹"), pattern));
            body.Controls.Add(Slider(L.T("边框宽度"), 10, 40, out width, out widthText));
            body.Controls.Add(Slider(L.T("针脚大小"), 4, 10, out stitch, out stitchText));
            active = Toggle(L.T("仅装饰当前焦点窗口"), x => settings.ActiveOnly = x);
            dim = Toggle(L.T("淡化后台窗口"), x => settings.DimInactive = x);
            FlowLayoutPanel options = new FlowLayoutPanel { Width = 730, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
            active.Margin = new Padding(0, 7, 36, 7); options.Controls.Add(active); options.Controls.Add(dim); body.Controls.Add(options);
            body.Controls.Add(new Label { Text = L.T("小贴士：圣诞款与中国风款建议搭配 32px 边框、4px 针脚。\n独立应用规则优先于全局设置；窗口最大化或全屏时会自动隐藏边框。"), AutoSize = true, ForeColor = Color.FromArgb(118, 126, 113), Margin = new Padding(0, 7, 0, 0) });
            return page;
        }
        private TabPage Applications()
        {
            TabPage page = new TabPage(L.T("应用与配色")) { BackColor = BackColor, Padding = new Padding(14) };
            TableLayoutPanel grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 39)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(grid);
            search = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 3, 12, 5), AccessibleName = L.T("搜索应用进程名") };
            search.TextChanged += delegate { RefreshApps(true); }; grid.Controls.Add(search, 0, 0);
            defaultEnabled = Toggle(L.T("新窗口默认穿毛衣"), x => settings.DefaultEnabled = x); grid.Controls.Add(defaultEnabled, 1, 0);
            TableLayoutPanel left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 0, 12, 0) };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            apps = new CheckedListBox { Name = "Applications", Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(237, 239, 228) };
            apps.SelectedIndexChanged += delegate { if (!refreshingApps) LoadRule(); };
            apps.ItemCheck += delegate(object sender, ItemCheckEventArgs args)
            {
                if (loading || refreshingApps) return;
                settings.SetEnabled((string)apps.Items[args.Index], args.NewValue == CheckState.Checked); Changed();
                string changedApp = (string)apps.Items[args.Index];
                BeginInvoke((Action)delegate { if (!IsDisposed && selectedApp == changedApp) appEnabled.Checked = !settings.IsExcluded(changedApp); });
            };
            left.Controls.Add(apps, 0, 0);
            TableLayoutPanel bulk = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, AutoSize = true, Margin = Padding.Empty };
            bulk.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); bulk.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            bulk.RowStyles.Add(new RowStyle(SizeType.AutoSize)); bulk.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bulk.Controls.Add(MakeButton(L.T("全部开启"), delegate { AllApps(true); }), 0, 0);
            bulk.Controls.Add(MakeButton(L.T("全部关闭"), delegate { AllApps(false); }), 1, 0);
            bulk.Controls.Add(MakeButton(L.T("添加"), AddApp), 0, 1); left.Controls.Add(bulk, 0, 1);
            bulk.Controls.Add(MakeButton(L.T("重新识别"), delegate
            {
                manager.RefreshWindows(); RefreshApps(true); RefreshState();
                status.Text = RuntimeAccess.Notice ?? (manager.LastDiscoverError == null
                    ? String.Format(L.T("已重新扫描：发现 {0} 个窗口"), manager.Borders.Count) : L.T("窗口识别失败：") + manager.LastDiscoverError);
            }), 1, 1);
            foreach (Button button in bulk.Controls)
            {
                button.AutoSize = false; button.AutoEllipsis = true;
                button.Dock = DockStyle.Fill; button.Padding = new Padding(3, 2, 3, 2);
            }
            left.Controls.Add(new Label { Text = L.T("输入进程名过滤；勾选即可开启边框"), Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = Color.FromArgb(118, 126, 113) }, 0, 2);
            grid.Controls.Add(left, 0, 1);
            FlowLayoutPanel editor = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            FitFlowContents(editor);
            appTitle = new Label { Name = "AppTitle", Text = L.T("选择左侧应用，定制专属毛衣"), Font = new Font(Font.FontFamily, 11, FontStyle.Bold), AutoSize = true, Margin = new Padding(0, 0, 0, 8) }; editor.Controls.Add(appTitle);
            appEnabled = new CheckBox { Text = L.T("启用边框"), AutoSize = true }; appEnabled.CheckedChanged += delegate { MarkRuleDirty(true); }; editor.Controls.Add(appEnabled);
            FlowLayoutPanel colorRow = new FlowLayoutPanel { Width = 390, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
            appColor = new TextBox { Name = "AppColor", Width = 116, AccessibleName = L.T("应用颜色 #RRGGBB") }; colorChip = new Label { Name = "ColorChip", Width = 26, Height = 26, BackColor = Color.Gray };
            colorRow.Controls.Add(appColor); colorRow.Controls.Add(colorChip);
            colorRow.Controls.Add(MakeButton(L.T("选色"), delegate
            {
                using (ColorDialog dialog = new ColorDialog())
                { if (Regex.IsMatch(appColor.Text, "^#[0-9a-fA-F]{6}$")) dialog.Color = ColorTranslator.FromHtml(appColor.Text); if (dialog.ShowDialog(this) == DialogResult.OK) appColor.Text = String.Format("#{0:X2}{1:X2}{2:X2}", dialog.Color.R, dialog.Color.G, dialog.Color.B); }
            }));
            appColor.TextChanged += delegate { RefreshColorChip(); MarkRuleDirty(true); };
            editor.Controls.Add(new Label { Text = L.T("边框颜色（留空则自动提取应用配色）"), AutoSize = true, Margin = new Padding(0, 9, 0, 2) }); editor.Controls.Add(colorRow);
            appPattern = Combo((new string[] { L.T("跟随全局花纹") }).Concat(Preferences.PatternNames).ToArray()); appPattern.Name = "AppPattern"; appPattern.Width = 330; appPattern.SelectedIndexChanged += delegate { MarkRuleDirty(true); }; editor.Controls.Add(appPattern);
            FlowLayoutPanel widthRow = new FlowLayoutPanel { Width = 385, Height = 38 };
            appWidth = new NumericUpDown { Minimum = 0, Maximum = 40, Width = 70 }; appWidth.ValueChanged += delegate { MarkRuleDirty(true); };
            widthRow.Controls.Add(new Label { Text = L.T("宽度"), AutoSize = true, Padding = new Padding(0, 5, 0, 0) }); widthRow.Controls.Add(appWidth);
            widthRow.Controls.Add(new Label { Text = L.T("0 = 跟随全局"), AutoSize = true, Padding = new Padding(4, 5, 0, 0) }); editor.Controls.Add(widthRow);
            FlowLayoutPanel actions = new FlowLayoutPanel { Width = 390, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
            applyRuleButton = MakeButton(L.T("应用此规则"), ApplyRule);
            actions.Controls.Add(applyRuleButton); actions.Controls.Add(MakeButton(L.T("恢复应用默认"), delegate
            {
                if (selectedApp == null) return;
                settings.Rules.RemoveAll(r => r.App == selectedApp); settings.Excluded.RemoveAll(x => x == selectedApp); Changed(); RefreshApps(true, false);
            })); editor.Controls.Add(actions); grid.Controls.Add(editor, 1, 1);
            return page;
        }
        private TabPage SystemPage()
        {
            FlowLayoutPanel body; TabPage page = Page(L.T("运行与设置"), out body);
            accessNotice = new Label { Name = "AccessNotice", Text = RuntimeAccess.Notice ?? "", Visible = RuntimeAccess.Limited, AutoSize = true, ForeColor = Color.FromArgb(161, 68, 52) };
            body.Controls.Add(accessNotice);
            performance = Combo(new string[] { L.T("均衡 · 推荐"), L.T("流畅 · 更快跟随"), L.T("节能 · 降低更新频率") });
            performance.SelectedIndexChanged += delegate { if (!loading && performance.SelectedIndex >= 0) { settings.Performance = new string[] { "Balanced", "Smooth", "Eco" }[performance.SelectedIndex]; Changed(); } };
            body.Controls.Add(Field(L.T("性能模式"), performance));
            hideResize = Toggle(L.T("缩放窗口时暂隐边框"), x => settings.HideWhileResizing = x);
            fullscreen = Toggle(L.T("全屏时自动隐藏所有边框"), x => settings.PauseOnFullscreen = x);
            battery = Toggle(L.T("电池供电时自动省电"), x => settings.BatterySaver = x);
            hotkey = Toggle(L.T("启用全局暂停快捷键 (Ctrl + Alt + S)"), x => settings.HotkeyEnabled = x);
            startup = new CheckBox { Text = L.T("开机登录时自动启动"), AutoSize = true, Margin = new Padding(0, 4, 0, 4), Enabled = !manager.IsVerification };
            startup.CheckedChanged += delegate
            {
                if (loading || manager.IsVerification) return;
                try { StartupRegistration.Set(startup.Checked); status.Text = startup.Checked ? L.T("已开启登录后自动运行") : L.T("已关闭自动运行"); }
                catch (Exception error) { ShowError(error.Message); loading = true; startup.Checked = !startup.Checked; loading = false; }
            };
            body.Controls.Add(hideResize); body.Controls.Add(fullscreen); body.Controls.Add(battery); body.Controls.Add(hotkey); body.Controls.Add(startup);
            keyStatus = new Label { AutoSize = true, ForeColor = Color.FromArgb(118, 126, 113), Margin = new Padding(0, 4, 0, 7) }; body.Controls.Add(keyStatus);
            FlowLayoutPanel files = new FlowLayoutPanel { Width = 700, MaximumSize = new Size(700, 0), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
            files.Controls.Add(MakeButton(L.T("导出配置"), Export)); files.Controls.Add(MakeButton(L.T("导入配置"), Import));
            files.Controls.Add(MakeButton(L.T("恢复默认"), Reset)); files.Controls.Add(MakeButton(L.T("设置目录"), Diagnostics.OpenFolder));
            files.Controls.Add(MakeButton(L.T("导出诊断"), ExportDiagnostics)); body.Controls.Add(files);
            metrics = new Label { AutoSize = true, ForeColor = Color.FromArgb(118, 126, 113), Margin = new Padding(0, 5, 0, 6) }; body.Controls.Add(metrics);
            body.Controls.Add(new Label { Text = L.T("WINDOW SWEATERS 0.1.0 · Windows 10 / 11 · GPL-3.0\n致敬 saragordic/window-sweaters 的开源 Windows 实现"), AutoSize = true, ForeColor = Color.FromArgb(118, 126, 113), Margin = new Padding(0, 8, 0, 0) });
            return page;
        }
        private void AllApps(bool enabled)
        {
            settings.DefaultEnabled = enabled;
            foreach (string name in manager.AppNames()) settings.SetEnabled(name, enabled);
            Changed(); Sync(false);
        }
        private void AddApp()
        {
            using (Form dialog = new Form { Text = L.T("添加应用规则"), ClientSize = new Size(390, 150), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Font = Font, BackColor = BackColor, ForeColor = ForeColor })
            {
                TextBox input = new TextBox { Location = new Point(20, 48), Width = 348 };
                dialog.Controls.Add(new Label { Text = L.T("输入进程名，例如 code.exe 或 chrome"), AutoSize = true, Location = new Point(20, 17) }); dialog.Controls.Add(input);
                Button ok = MakeButton(L.T("添加"), delegate
                {
                    if (!Regex.IsMatch(input.Text.Trim(), "^[a-zA-Z0-9_. -]{1,120}$")) { MessageBox.Show(dialog, L.T("请输入有效的进程名称。"), L.T("添加规则")); return; }
                    string key = Preferences.AppKey(input.Text); if (key.Length == 0) return;
                    settings.Rule(key, true); selectedApp = key; Changed(); dialog.DialogResult = DialogResult.OK;
                }); ok.Location = new Point(270, 94); dialog.Controls.Add(ok); dialog.AcceptButton = ok;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    string added = Preferences.AppKey(input.Text);
                    search.Clear(); RefreshApps(true); apps.SelectedItem = added; LoadRule();
                }
            }
        }
        private void RefreshApps(bool force = false, bool preserveEditor = true)
        {
            if (IsDisposed || apps == null) return;
            string filter = search.Text.Trim();
            string[] names = manager.AppNames().Where(x => x.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            if (!force && names.SequenceEqual(apps.Items.Cast<string>())) return;
            string prior = apps.SelectedItem as string ?? selectedApp;
            refreshingApps = true; apps.BeginUpdate(); apps.Items.Clear();
            foreach (string name in names) apps.Items.Add(name, !settings.IsExcluded(name));
            if (prior != null && apps.Items.Contains(prior)) apps.SelectedItem = prior;
            else if (apps.Items.Count > 0) apps.SelectedIndex = 0;
            apps.EndUpdate(); refreshingApps = false;
            if (!preserveEditor || selectedApp == null || selectedApp != apps.SelectedItem as string) LoadRule();
        }
        private void MarkRuleDirty(bool dirty)
        {
            if (loading || refreshingApps || applyRuleButton == null) return;
            if (dirty && selectedApp != null)
            {
                applyRuleButton.BackColor = Color.FromArgb(37, 74, 61);
                applyRuleButton.ForeColor = Color.FromArgb(255, 253, 247);
                applyRuleButton.FlatAppearance.BorderColor = Color.FromArgb(37, 74, 61);
            }
            else
            {
                applyRuleButton.BackColor = Color.FromArgb(244, 242, 232);
                applyRuleButton.ForeColor = ForeColor;
                applyRuleButton.FlatAppearance.BorderColor = Color.FromArgb(193, 200, 182);
            }
        }
        private void LoadRule()
        {
            bool prevLoading = loading; loading = true;
            selectedApp = apps.SelectedItem as string;
            appTitle.Text = selectedApp ?? L.T("选择左侧应用，定制专属毛衣");
            bool available = selectedApp != null;
            appEnabled.Enabled = appColor.Enabled = appPattern.Enabled = appWidth.Enabled = available;
            if (!available) { appColor.Clear(); appPattern.SelectedIndex = 0; appWidth.Value = 0; loading = prevLoading; MarkRuleDirty(false); return; }
            AppRule rule = settings.Rule(selectedApp);
            appEnabled.Checked = !settings.IsExcluded(selectedApp); appColor.Text = rule == null ? "" : rule.ColorHex ?? "";
            appPattern.SelectedIndex = rule == null || rule.Pattern == null ? 0 : Array.IndexOf(Preferences.Patterns, rule.Pattern) + 1;
            appWidth.Value = rule == null ? 0 : rule.Width;
            RefreshColorChip();
            loading = prevLoading;
            MarkRuleDirty(false);
        }
        private void RefreshColorChip()
        {
            string hex = appColor.Text.Trim();
            colorChip.BackColor = Regex.IsMatch(hex, "^#[0-9a-fA-F]{6}$") ? ColorTranslator.FromHtml(hex)
                : selectedApp == null ? Color.Transparent : settings.AutomaticColorFor(selectedApp, null);
        }
        private void ApplyRule()
        {
            if (selectedApp == null) return;
            string hex = appColor.Text.Trim();
            if (hex.Length > 0 && !Regex.IsMatch(hex, "^#[0-9a-fA-F]{6}$")) { ShowError(L.T("颜色格式应为 #RRGGBB，例如 #638F77。")); return; }
            if (appWidth.Value > 0 && appWidth.Value < 10) { ShowError(L.T("宽度请输入 0（跟随全局）或 10–40。")); return; }
            AppRule rule = settings.Rule(selectedApp, true); rule.ColorHex = hex.Length == 0 ? null : hex.ToUpperInvariant();
            rule.Pattern = appPattern.SelectedIndex <= 0 ? null : Preferences.Patterns[appPattern.SelectedIndex - 1]; rule.Width = (int)appWidth.Value;
            settings.SetEnabled(selectedApp, appEnabled.Checked); Changed(); RefreshApps(true, false);
        }
        private void Export()
        {
            using (SaveFileDialog dialog = new SaveFileDialog { Filter = L.T("JSON 配置|*.json"), FileName = "window-sweaters-settings.json" })
                if (dialog.ShowDialog(this) == DialogResult.OK) try { settings.Write(dialog.FileName); status.Text = L.T("配置已导出"); } catch (Exception error) { ShowError(error.Message); }
        }
        private void Import()
        {
            using (OpenFileDialog dialog = new OpenFileDialog { Filter = L.T("JSON 配置|*.json") })
                if (dialog.ShowDialog(this) == DialogResult.OK) try
                {
                    Preferences imported = Preferences.Read(dialog.FileName);
                    if (MessageBox.Show(this, L.T("用此配置替换当前外观、应用规则及语言？自动启动选项保持不变。"), L.T("导入配置"), MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                    settings.CopyFrom(imported); Changed(); Sync(false);
                }
                catch (Exception error) { ShowError(L.T("配置导入失败：") + error.Message); }
        }
        private void Reset()
        {
            if (MessageBox.Show(this, L.T("恢复默认外观并清除应用规则？自动启动选项保持不变。"), L.T("恢复默认"), MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            settings.CopyFrom(new Preferences { Language = settings.Language }); Changed(); Sync(false);
        }
        private void ExportDiagnostics()
        {
            using (SaveFileDialog dialog = new SaveFileDialog { Filter = L.T("文本|*.txt"), FileName = "window-sweaters-diagnostics.txt" })
                if (dialog.ShowDialog(this) == DialogResult.OK) try { File.WriteAllText(dialog.FileName, Diagnostics.Describe(manager, hotkeyStatus())); status.Text = L.T("诊断信息已导出"); } catch (Exception error) { ShowError(error.Message); }
        }
        private void ExternalChange() { if (!applying) Sync(); }
        private void Sync(bool preserveEditor = true)
        {
            loading = true;
            TranslateUi(); language.SelectedIndex = settings.Language == "en" ? 1 : 0;
            appTitle.Text = selectedApp ?? L.T("选择左侧应用，定制专属毛衣");
            pattern.SelectedIndex = Array.IndexOf(Preferences.Patterns, settings.Pattern);
            width.Value = settings.Width; stitch.Value = settings.Stitch;
            widthText.Text = settings.Width + " px"; stitchText.Text = settings.Stitch + " px";
            active.Checked = settings.ActiveOnly; dim.Checked = settings.DimInactive; hideResize.Checked = settings.HideWhileResizing;
            fullscreen.Checked = settings.PauseOnFullscreen; hotkey.Checked = settings.HotkeyEnabled; battery.Checked = settings.BatterySaver;
            defaultEnabled.Checked = settings.DefaultEnabled; performance.SelectedIndex = Array.IndexOf(new string[] { "Balanced", "Smooth", "Eco" }, settings.Performance);
            try { startup.Checked = !manager.IsVerification && StartupRegistration.Enabled; } catch { startup.Checked = false; }
            loading = false; RefreshApps(true, preserveEditor); preview.Invalidate(); RefreshState();
            if (!pendingSave) status.Text = RuntimeAccess.Notice ?? L.T(Preferences.LoadNotice) ?? L.T("修改自动保存 · 关闭窗口后将在托盘后台运行");
        }
        private void RefreshState()
        {
            pauseButton.Text = manager.Paused ? L.T("继续效果") : L.T("暂停效果");
            live.Text = "WINDOW SWEATERS  /  " + (manager.Paused ? L.T("已暂停") : manager.FullscreenSuspended ? L.T("全屏中 · 已收起") : L.T("编织中")) + "  /  " + manager.Borders.Count + L.T(" 个窗口");
            keyStatus.Text = hotkeyStatus();
            accessNotice.Text = RuntimeAccess.Notice ?? "";
            metrics.Text = String.Format(L.T("{0} 个窗口 · 边框画布约 {1:F1} MB · 纹理缓存 {2}/48 · 错误 {3}"), manager.Borders.Count, manager.SurfaceBytes / 1048576.0, KnitRenderer.CacheCount, manager.FailureCount);
        }
        private void Changed()
        {
            if (loading) return;
            applying = true;
            try { manager.Changed(); } finally { applying = false; }
            preview.Invalidate(); pendingSave = true; saveTimer.Stop(); saveTimer.Start();
            status.Text = L.T("样式已更新 · 正在保存"); RefreshState();
        }
        private void Save()
        {
            if (!pendingSave || manager.IsVerification) return;
            string error;
            if (settings.Save(out error)) { pendingSave = false; status.ForeColor = Color.FromArgb(109, 125, 105); status.Text = L.T("设置已保存 · 关闭窗口后将在托盘后台运行"); }
            else ShowError(L.T("设置保存失败：") + error);
        }
        private void ShowError(string error) { status.Text = error; status.ForeColor = Color.FromArgb(161, 68, 52); }
        private void FitToScreen()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (Height > area.Height) { MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), 520); Height = area.Height; Top = area.Top; }
            if (Width > area.Width) { MinimumSize = new Size(640, MinimumSize.Height); Width = area.Width; Left = area.Left; }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) { saveTimer.Stop(); Save(); base.OnFormClosing(e); }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { manager.SettingsChanged -= ExternalChange; saveTimer.Dispose(); refreshTimer.Dispose(); }
            base.Dispose(disposing);
        }
    }

    internal sealed class PreviewPanel : Panel
    {
        private readonly Preferences settings;
        internal PreviewPanel(Preferences value) { settings = value; DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.FromArgb(226, 231, 217));
            float scale = Math.Min(Width / 680f, Height / 168f);
            g.TranslateTransform((Width - 680 * scale) / 2, (Height - 168 * scale) / 2); g.ScaleTransform(scale, scale);
            bool christmas = settings.Pattern == "Christmas", chinese = settings.Pattern == "Chinese";
            string themeTitle = christmas ? L.T("圣诞快乐") : chinese ? L.T("灯火可亲") : L.T("让桌面，暖一点。");
            string themeNote = christmas ? L.T("把圣诞树与雪花，织进冬日桌面。") : chinese ? L.T("朱红映鎏金，一针一线皆是喜气。") : L.T("每个窗口，都有专属配色。");
            DrawCard(g, 31, 25, 284, 118, "explorer", themeTitle, themeNote);
            DrawCard(g, 354, 25, 284, 118, "claude", L.T("一针一线，都是温度。"), L.T("细腻针织 · 鼠标穿透 · 丝滑跟随"));
        }
        private void DrawCard(Graphics g, int x, int y, int w, int h, string app, string title, string subtitle)
        {
            int band = Math.Max(7, Math.Min(25, (int)Math.Round(settings.WidthFor(app) * .75)));
            using (Bitmap border = KnitRenderer.Border(w, h, band, 9, settings.ColorFor(app, null), settings.PatternFor(app), settings.Stitch * .75f, false))
                g.DrawImageUnscaled(border, x - band, y - band);
            using (GraphicsPath path = KnitRenderer.Rounded(new RectangleF(x, y, w, h), 9))
            using (SolidBrush paper = new SolidBrush(Color.FromArgb(255, 253, 247))) g.FillPath(paper, path);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(203, 166, 139)))
            for (int i = 0; i < 3; i++) g.FillEllipse(dot, x + 14 + i * 12, y + 13, 5, 5);
            string uiFont = L.Language == "en" ? "Segoe UI" : "Microsoft YaHei UI";
            using (Font heading = new Font(uiFont, 11.5f, FontStyle.Bold))
            using (Font caption = new Font(uiFont, 8.5f))
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(62, 75, 63)))
            {
                using (StringFormat line = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(title, heading, ink, new RectangleF(x + 15, y + 43, w - 30, 31), line);
                    g.DrawString(subtitle, caption, ink, new RectangleF(x + 16, y + 77, w - 32, 26), line);
                }
            }
        }
    }
}
