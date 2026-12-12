namespace PanelDeck;

internal sealed class SettingsView : UserControl
{
    private readonly Controller controller;
    private readonly List<ThemeTile> tiles = new();
    private TableLayoutPanel? themeGallery;
    private ThemePackDescriptor[] externalThemes = [];
    private string selectedTheme = PanelThemes.All[0].Id;
    private bool themeEdited, refreshingTheme;
    private readonly HashSet<string> favorites = new();
    private readonly UiButton quickPreview = UiTheme.Button("预览所选 ↗");
    private UiButton? favorite;
    private CheckBox? repairAutomatic;
    private int galleryRequest;
    internal bool Saving { get; private set; }
    internal Button SaveButton { get; }
    internal int SelectedSection { get; private set; } = -1;
    private readonly Label message = UiTheme.Label("", 9, UiTheme.Muted);
    private Label? pairing;
    private Label? linkStatus;
    private ComboBox? pairingAddress;
    private PictureBox? pairingImage;
    private string? renderedPairing;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };
    private readonly Panel pages = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<int, UserControl> sections = new();
    private readonly List<Action<Settings>> copyEdits = new();
    private static readonly string[] sectionNames = ["连接与配对", "面板外观", "手机屏幕", "采集与运行", "运行环境"];
    private readonly List<UiButton> navButtons = new();
    private string pairingCode = "";
    private Action? refreshAddresses;
    private readonly CheckBox otherAdapters = new() { Text = "显示虚拟网卡等其他地址", AutoSize = true, Visible = false };
    private bool tabActive;
    internal SettingsView(Controller controller, Action<bool> reset)
    {
        SuspendLayout(); this.controller = controller;
        Dock = DockStyle.Fill; Size = new(1080, 760);
        Font = UiTheme.Font(10); BackColor = UiTheme.Background; ForeColor = UiTheme.Ink; AutoScaleMode = AutoScaleMode.None;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new(0) };
        root.ColumnStyles.Add(new(SizeType.Absolute, 208)); root.ColumnStyles.Add(new(SizeType.Percent, 100)); Controls.Add(root);
        var sidebar = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Sidebar, Margin = new(0) }; root.Controls.Add(sidebar);
        var title = UiTheme.Label("设置", 17, bold: true); title.Location = new(24, 28); sidebar.Controls.Add(title);
        foreach (var name in sectionNames) {
            int index = navButtons.Count; var nav = UiTheme.Button(name, () => SelectPage(index)); nav.SidebarItem = true; nav.SetBounds(16, 78 + index * 46, 176, 40); navButtons.Add(nav); sidebar.Controls.Add(nav);
        }
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new(28, 25, 28, 18), Margin = new(0) };
        body.RowStyles.Add(new(SizeType.Percent, 100)); body.RowStyles.Add(new(SizeType.Absolute, 52)); body.RowStyles.Add(new(SizeType.Absolute, 44)); root.Controls.Add(body, 1, 0); body.Controls.Add(pages);
        message.AutoSize = false; message.Dock = DockStyle.Fill; message.Padding = new(0, 8, 0, 0); body.Controls.Add(message);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new(0) };
        SaveButton = UiTheme.Button("保存设置", primary: true); var discard = UiTheme.Button("放弃修改", () => reset(false));
        SaveButton.Click += async (_, _) => {
            var next = controller.Settings.Copy();
            foreach (var copy in copyEdits) copy(next);
            Saving = true; Enabled = false;
            try { await controller.ApplySettings(next, themeEdited ? selectedTheme : null, repairAutomatic?.Checked == true); Saving = false; reset(true); }
            catch (Exception ex) { message.Text = "保存失败：" + ex.Message; }
            finally { Saving = false; if (!IsDisposed) Enabled = true; }
        };
        quickPreview.Visible = false;
        actions.Controls.AddRange([SaveButton, discard, quickPreview]); body.Controls.Add(actions);
        timer.Tick += (_, _) => {
            RefreshPairing(); RefreshThemeSelection();
            if (SelectedSection == 1 && controller.Themes.HasPendingChanges) RefreshThemeGallery();
            if (SelectedSection == 0 && linkStatus != null) linkStatus.Text = controller.LinkDiagnostics;
        };
        UiTheme.ApplyBackground(this);
        AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96); ResumeLayout(true);
    }
    internal void ActivateTab() {
        if (SelectedSection < 0) SelectPage(0);
        tabActive = true;
        if (SelectedSection == 0) refreshAddresses?.Invoke();
        if (SelectedSection == 1) RefreshThemeGallery();
        RefreshThemeSelection();
        timer.Start();
    }
    internal void DeactivateTab() {
        tabActive = false;
        timer.Stop();
        controller.Pairing.Close();
        pairingCode = "";
        RefreshPairing();
    }
    internal void ShowResult(string text) => message.Text = text;
    internal void SelectPage(int index) {
        if (SelectedSection == index) return;
        var previous = SelectedSection;
        if (!sections.TryGetValue(index, out var section)) {
            var grid = index switch {
                0 => BuildNetwork(), 1 => BuildAppearance(), 2 => BuildDisplay(),
                3 => BuildHardware(), 4 => BuildEnvironment(),
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
            section = new UserControl { Dock = DockStyle.Fill, AutoScroll = true, Margin = new(0), Visible = false };
            section.SuspendLayout();
            section.Controls.Add(grid);
            grid.ResumeLayout(false);
            section.AutoScaleMode = AutoScaleMode.Dpi;
            section.AutoScaleDimensions = new SizeF(96, 96);
            pages.Controls.Add(section);
            section.ResumeLayout(true);
            sections.Add(index, section);
        }
        if (previous >= 0) {
            sections[previous].Hide();
            navButtons[previous].Selected = false;
        }
        SelectedSection = index;
        quickPreview.Visible = index == 1;
        navButtons[index].Selected = true;
        section.Show();
        if (index == 0 && tabActive) refreshAddresses?.Invoke();
        if (index == 1) RefreshThemeGallery();
    }
    private TableLayoutPanel BuildNetwork() {
        var s = controller.Settings;
        var address = new ComboBox();
        var port = Number(1024, 65535);
        var revoke = new CheckBox { Text = "撤销所有手机配对，保存后需重新配对", AutoSize = true };
        copyEdits.Add(next => {
            next.ListenAddress = address.Text;
            next.Port = (int)port.Value;
            if (revoke.Checked) next.Token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        });
        var network = Page("连接与配对", "在同一局域网，把这台电脑连接到手机。");
        Section(network, "手机连接");
        var urls = pairingAddress = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "手机可访问的电脑地址" };
        urls.SelectedIndexChanged += (_, _) => RefreshPairing();
        Row(network, "电脑地址", urls);
        Row(network, "", otherAdapters);
        otherAdapters.CheckedChanged += (_,_) => refreshAddresses?.Invoke();
        var pair = UiTheme.Button("生成配对码", () => { pairingCode = controller.Pairing.Open(); RefreshPairing(); timer.Start(); }, primary: true); pair.Width = 160; Row(network, "临时配对", pair);
        pairing = UiTheme.Label("尚未开启配对", 19, UiTheme.Blue, true);
        Row(network, "配对码", pairing);
        pairingImage = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize, AccessibleName = "手机配对二维码", Visible = false };
        Row(network, "手机扫码", pairingImage);
        Hint(network, "选择与手机同一局域网的电脑地址，在手机上扫码或手输地址和配对码。配对码 5 分钟内单次有效。");
        Section(network, "连接选项");
        address.DropDownStyle = ComboBoxStyle.DropDownList; address.Items.Add("0.0.0.0");
        if (!address.Items.Contains(s.ListenAddress)) address.Items.Add(s.ListenAddress); address.SelectedItem = s.ListenAddress; Row(network, "网卡地址", address);
        port.Value = s.Port; Row(network, "端口", port); Hint(network, "默认网卡 0.0.0.0 表示接收所有网卡的局域网连接。更改后先保存，再重新打开设置配对。");
        var setup = UiTheme.Button("允许局域网连接…"); setup.Width = 190;
        void UpdateFirewallAction() => setup.Enabled = port.Value == controller.Settings.Port;
        port.ValueChanged += (_, _) => UpdateFirewallAction();
        setup.Click += async (_, _) => {
            int savedPort = controller.Settings.Port;
            if (port.Value != savedPort) return;
            if (MessageBox.Show(this, $"允许手机通过专用局域网连接已保存的端口 {savedPort}？此次配置需要管理员授权。", "允许局域网连接", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            setup.Enabled = false;
            try { await WindowsSetup.Run(savedPort); if (!IsDisposed) message.Text = $"已允许局域网连接端口 {savedPort}。"; }
            catch (Exception ex) { message.Text = ex.Message; }
            finally { if (!IsDisposed) UpdateFirewallAction(); }
        };
        Row(network, "无法连接时", setup); Row(network, "配对管理", revoke);
        Hint(network, "仅用于可信的家庭或办公室网络。修改端口后先保存，再允许新端口的局域网连接。");
        bool loading = false;
        refreshAddresses = async () => {
            if (loading) return;
            loading = true;
            try { await LoadAddresses(urls, address); }
            finally { loading = false; }
        };
        Section(network, "联动诊断");
        linkStatus = UiTheme.Label(controller.LinkDiagnostics, 9, UiTheme.Ink);
        Row(network, "手机反馈", linkStatus);
        var refresh = UiTheme.Button("刷新地址与诊断", () => {
            refreshAddresses?.Invoke(); linkStatus.Text = controller.LinkDiagnostics;
        });
        refresh.Width = 182; Row(network, "重新检测", refresh);
        return network;
    }
    private async Task LoadAddresses(ComboBox urls, ComboBox address) {
        try {
            var result = await Task.Run(controller.AddressOptions);
            if (IsDisposed || Disposing) return;
            string? previous = urls.SelectedItem as string;
            otherAdapters.Visible = result.All.Length > result.Preferred.Length;
            urls.Items.Clear(); urls.Items.AddRange(otherAdapters.Checked ? result.All : result.Preferred);
            if (urls.Items.Count > 0) urls.SelectedIndex = previous != null && urls.Items.Contains(previous) ? urls.Items.IndexOf(previous) : 0;
            else message.Text = "尚未发现可配对的电脑地址，请检查局域网连接。";
            foreach (var ip in result.Ips)
                if (!address.Items.Contains(ip)) address.Items.Add(ip);
        } catch (Exception ex) {
            if (!IsDisposed && !Disposing) message.Text = "读取地址失败：" + ex.Message;
        }
    }
    private TableLayoutPanel BuildAppearance() {
        var appearance = Page("面板外观", "可先预览所选主题。保存后同步到手机，离线时会在下次连接后应用。");
        void Preview(bool landscape) {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                controller.PreviewUrl(selectedTheme, landscape)) { UseShellExecute = true }); }
            catch (Exception error) { ShowResult("预览打开失败，请检查默认浏览器。" + error.Message); }
        }
        var previews = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top, Margin = new(0, 0, 0, 12) };
        var portraitPreview = UiTheme.Button("竖屏预览 ↗", () => Preview(false)); portraitPreview.Width = 134;
        var landscapePreview = UiTheme.Button("横屏预览 ↗", () => Preview(true)); landscapePreview.Width = 134;
        quickPreview.Click += (_,_) => Preview(true);
        var shortcuts = UiTheme.Button("收藏与最近 ▾");
        shortcuts.Width = 138;
        shortcuts.Click += (_,_) => {
            var menu = new ContextMenuStrip();
            menu.Closed += (_,_) => menu.Dispose();
            void AddGroup(string title, IEnumerable<string> ids) {
                menu.Items.Add(new ToolStripMenuItem(title) { Enabled = false });
                int count = 0;
                foreach (var id in ids.Distinct()) {
                    var tile = tiles.Find(t => t.ThemeId == id);
                    if (tile == null) continue;
                    var item = new ToolStripMenuItem(tile.Text) { Checked = tile.Checked };
                    item.Click += (_,_) => {
                        if (tile.IsDisposed) return;
                        tile.Checked = true; themeEdited = true;
                        sections[1].ScrollControlIntoView(tile); tile.Focus();
                    };
                    menu.Items.Add(item); count++;
                }
                if (count == 0) menu.Items.Add(new ToolStripMenuItem("暂无主题") { Enabled = false });
            }
            AddGroup("收藏",favorites);
            menu.Items.Add(new ToolStripSeparator());
            AddGroup("最近使用",controller.Settings.RecentThemes.Prepend(controller.Settings.PanelTheme));
            menu.Show(shortcuts,0,shortcuts.Height);
        };
        favorites.UnionWith(controller.Settings.FavoriteThemes);
        copyEdits.Add(next => next.FavoriteThemes = favorites.ToArray());
        favorite = UiTheme.Button("☆ 收藏");
        favorite.Width = 112;
        favorite.Click += (_,_) => {
            if (!favorites.Add(selectedTheme)) favorites.Remove(selectedTheme);
            RefreshFavorite();
        };
        previews.Controls.AddRange([portraitPreview, landscapePreview,shortcuts,favorite]);
        appearance.RowStyles.Add(new(SizeType.AutoSize));
        appearance.Controls.Add(previews, 0, appearance.RowCount++);
        appearance.SetColumnSpan(previews, 2);
        themeGallery = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Margin = new(0) };
        for (int i = 0; i < 3; i++) themeGallery.ColumnStyles.Add(new(SizeType.Percent, 100f / 3));
        int galleryRow = appearance.RowCount++;
        appearance.RowStyles.Add(new(SizeType.AutoSize));
        appearance.Controls.Add(themeGallery, 0, galleryRow);
        appearance.SetColumnSpan(themeGallery, 2);
        var openFolder = UiTheme.Button("打开主题文件夹 ↗", () => {
            try {
                var path = System.IO.Directory.CreateDirectory(controller.Themes.Root).FullName;
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            } catch (Exception ex) { message.Text = "无法打开主题文件夹：" + ex.Message; }
        });
        openFolder.Width = 178;
        var import = UiTheme.Button("导入主题 ZIP…");
        import.Width = 178;
        import.Click += async (_, _) => await ImportTheme();
        Row(appearance, "外置主题", import);
        Row(appearance, "", openFolder);
        Hint(appearance, "导入 ZIP 后可预览，再保存为手机主题。也可把解压后的主题放入文件夹。");
        return appearance;
    }
    private async Task ImportTheme() {
        using var dialog = new OpenFileDialog { Filter = "主题 ZIP|*.zip", Title = "导入曜屏主题" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string path = dialog.FileName;
        Saving = true;
        Enabled = false;
        try {
            var archive = await Task.Run(() => ThemePacks.OpenArchive(path));
            string? backup;
            try { backup = await Task.Run(() => controller.Themes.InstallArchive(archive)); }
            catch (ThemePacks.ReplacementRequired conflict) {
                if (IsDisposed || MessageBox.Show(this, $"用「{archive.Theme.Name}」替换「{conflict.Existing.Name}」？两者的主题 ID 均为 {archive.Theme.Id}。", "替换已安装主题", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                backup = await Task.Run(() => controller.Themes.InstallArchive(archive, conflict.Existing.Version));
            }
            if (IsDisposed) return;
            ++galleryRequest;
            selectedTheme = archive.Theme.Id;
            themeEdited = true;
            UpdateThemeGallery(controller.Themes.Catalog);
            SetThemeSelection(archive.Theme.Id);
            message.Text = backup == null ? $"已导入「{archive.Theme.Name}」，可预览或保存选择。" : $"已导入主题。原目录其他文件保留于 {backup}";
        } catch (Exception ex) { if (!IsDisposed) message.Text = "导入失败：" + ex.Message; }
        finally { Saving = false; if (!IsDisposed) Enabled = true; }
    }
    private async void RefreshThemeGallery() {
        int request = ++galleryRequest;
        UpdateThemeGallery(controller.Themes.Catalog);
        try {
            var packs = await Task.Run(() => controller.Themes.Refresh(checkNow: true));
            if (IsDisposed || Disposing) return;
            await InvokeAsync(() => { if (request == galleryRequest) UpdateThemeGallery(packs); });
        } catch (Exception ex) { if (!IsDisposed) message.Text = "读取主题失败：" + ex.Message; }
    }
    private void UpdateThemeGallery(ThemePackDescriptor[] packs) {
        var gallery = themeGallery;
        if (gallery == null) return;
        if (tiles.Count != 0 && externalThemes.Select(pack => (pack.Id, pack.Version)).SequenceEqual(packs.Select(pack => (pack.Id, pack.Version)))) return;
        externalThemes = packs;
        gallery.SuspendLayout();
        try {
            int Px(int value) => (value * gallery.DeviceDpi + 48) / 96;
            foreach (var tile in tiles) tile.Dispose();
            tiles.Clear();
            gallery.RowStyles.Clear();
            var options = PanelThemes.All.Concat(packs.Select(pack => new PanelThemeOption(pack.Id, pack.Name, pack.Description)));
            foreach (var theme in options) {
                int index = tiles.Count;
                if (index % 3 == 0) gallery.RowStyles.Add(new(SizeType.Absolute, Px(154)));
                var tile = new ThemeTile(theme) { Dock = DockStyle.Fill, Margin = new(Px(3), Px(4), Px(7), Px(6)) };
                tile.CheckedChanged += (_, _) => {
                    if (!tile.Checked) return;
                    selectedTheme = theme.Id;
                    RefreshFavorite();
                    if (!refreshingTheme) themeEdited = true;
                };
                tile.Click += (_, _) => themeEdited = true;
                tiles.Add(tile);
                gallery.Controls.Add(tile, index % 3, index / 3);
            }
            if (!controller.Themes.IsKnown(selectedTheme)) {
                themeEdited = false;
                selectedTheme = PanelThemes.All[0].Id;
            }
            SetThemeSelection(themeEdited ? selectedTheme : controller.Settings.PanelTheme);
        } finally { gallery.ResumeLayout(true); }
    }
    private TableLayoutPanel BuildDisplay() {
        var s = controller.Settings;
        var screenOnDelay = Number(0, 60);
        var display = Page("手机屏幕", "简单联动，让手机跟随电脑的开关状态。");
        Section(display, "自动亮灭屏");
        var follow = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        follow.Items.AddRange(ScreenFollowModes.All);
        follow.SelectedIndex = Math.Max(0, Array.FindIndex(ScreenFollowModes.All, option => option.Id == s.ScreenFollow));
        Row(display, "熄屏依据", follow);
        var followDescription = Hint(display, ((ScreenFollowOption)follow.SelectedItem!).Description, 11, UiTheme.Ink);
        follow.SelectedIndexChanged += (_, _) => {
            followDescription.Text = ((ScreenFollowOption)follow.SelectedItem!).Description;
            screenOnDelay.Enabled = ((ScreenFollowOption)follow.SelectedItem!).Id == ScreenFollowModes.Display;
        };
        screenOnDelay.Value = s.ScreenOnDelaySeconds;
        screenOnDelay.Enabled = ((ScreenFollowOption)follow.SelectedItem!).Id == ScreenFollowModes.Display;
        Row(display, "亮屏延迟 · 秒", screenOnDelay);
        Hint(display, "显示器点亮后等待这么多秒再让手机亮屏，用来等显示器预热出画面；0 表示立即亮屏。只在“随电脑显示器”时生效。");
        Hint(display, "开关机模式下，锁屏、静置和游戏均不影响亮屏。显示器模式下，以 Windows 报告的亮灭状态为准；后台恢复运行不代表显示器已亮。断连保留 45 秒缓冲。");
        Hint(display, "显示器模式需要同时更新电脑端和手机端。旧版手机仍按开关机联动，请保持开关机模式，避免手机仍亮而帧率采集暂停。");
        Hint(display, "跟随 Windows 报告的控制台显示状态，不选择单个显示器。显示器电源键、KVM 或拔线不保证触发本功能；多屏行为请按实际连接验证。");
        if (!controller.DisplayStateAvailable) Hint(display, "当前 Windows 会话无法读取显示器电源状态；选择“随电脑显示器”时仍按电脑开关机联动。", 9, UiTheme.Blue);
        Section(display, "在手机上设置");
        Hint(display, "亮度由手机系统自动调节。显示主题可在电脑的“面板外观”或手机设置中选择；息屏方式在手机上设置。");
        Hint(display, "默认息屏会显示黑色遮罩，然后等待系统超时。若要立即熄灭屏幕，可在手机上授权“立即锁屏”。");
        Section(display, "临时息屏"); Hint(display, "主界面可以手动让手机息屏；点击“自动亮灭”即可恢复电脑与手机的联动。");
        copyEdits.Add(next => {
            next.ScreenFollow = ((ScreenFollowOption)follow.SelectedItem!).Id;
            next.ScreenOnDelaySeconds = (int)screenOnDelay.Value;
        });
        return display;
    }
    private TableLayoutPanel BuildHardware() {
        var s = controller.Settings;
        var sample = Number(1, 10);
        var sleepingSample = Number(5, 60);
        var fan = new ComboBox();
        var collector = new CheckBox { Text = "复用已安装的后台采集服务", AutoSize = true };
        var gameFps = new CheckBox { Text = "手机显示全屏游戏 FPS", AutoSize = true };
        var autoFull = new CheckBox { Text = "登录后自动完整采集", AutoSize = true };
        var startup = new CheckBox { Text = "登录 Windows 后启动", AutoSize = true };
        var minimized = new CheckBox { Text = "启动时只显示托盘图标", AutoSize = true };
        copyEdits.Add(next => {
            next.SampleSeconds = (int)sample.Value;
            next.SleepSampleSeconds = (int)sleepingSample.Value;
            next.CpuFanId = (fan.SelectedItem as FanOption)?.Id ?? "";
            next.UseCollectorService = collector.Checked;
            next.EnableGameFps = gameFps.Checked;
            next.AutoFullCollection = autoFull.Checked;
            next.StartWithWindows = startup.Checked;
            next.StartMinimized = minimized.Checked;
        });
        var hardware = Page("采集与运行", "调节采样速度，以及曜屏在电脑上的运行方式。");
        Section(hardware, "硬件数据");
        Hint(hardware, "完整采集提供游戏帧率及硬件支持的温度、功耗和风扇。可在下方开启自动采集，或在主界面仅授权本次运行。");
        sample.Value = s.SampleSeconds; sleepingSample.Value = s.SleepSampleSeconds; Row(hardware, "使用中采样 · 秒", sample); Row(hardware, "后台采样 · 秒", sleepingSample);
        Hint(hardware, "电脑窗口或手机面板可见、正在记录游戏会话时使用“使用中”周期。旧版手机按在线状态判断。");
        gameFps.Checked = s.EnableGameFps; Row(hardware, "游戏帧率", gameFps);
        Hint(hardware, "授权后自动跟随前台全屏或无边框全屏程序，无需游戏名单或额外安装。仅手机在线且亮屏时采集。FPS 统计系统显示事件，含可追踪的生成帧；暂不支持时显示 —。帧率本身不需要 PawnIO 驱动。");
        fan.DropDownStyle = ComboBoxStyle.DropDownList; fan.Items.Add(new FanOption("", "自动识别（部分主板为暂定）"));
        var current = controller.Current;
        current.Metrics.TryGetValue("cpuFan", out var cpuFan);
        foreach (var f in controller.Readings.Where(x => x.Type == "Fan" && !x.Kind.StartsWith("Gpu"))) {
            string hint = SensorSelection.IsProvisionalFanWarning(current.Warning) && cpuFan?.Source == f.Hardware + " · " + f.Name ? " · 推定 CPU_FAN" : "";
            fan.Items.Add(new FanOption(f.Id, f.Name + " · " + (f.Value.HasValue ? $"{f.Value:0} RPM" : "不可用") + hint));
        }
        if (s.CpuFanId.Length > 0 && !fan.Items.Cast<FanOption>().Any(f => f.Id == s.CpuFanId)) fan.Items.Add(new FanOption(s.CpuFanId, "已选接口（当前不可用）"));
        if (!controller.Readings.Any(x => x.Type == "Fan" && !x.Kind.StartsWith("Gpu")))
            Hint(hardware, "本机未检测到主板风扇传感器，风扇读数将显示 —。迷你主机或部分笔记本不向系统提供风扇转速。", 9, UiTheme.Blue);
        fan.SelectedIndex = Math.Max(0, fan.Items.Cast<FanOption>().ToList().FindIndex(f => f.Id == s.CpuFanId)); Row(hardware, "FAN 1 接口", fan);
        Hint(hardware, "FAN 1 的显示名称不代表实际主板接口。请按 BIOS 或接线确认，不会根据转速高低猜测。");
        Section(hardware, "启动与后台");
        autoFull.Checked = s.AutoFullCollection; Row(hardware, "完整采集", autoFull);
        Hint(hardware, "首次开启并保存时确认一次 UAC，以后登录自动完整采集。关闭也需确认 UAC。需当前登录账户为 Windows 管理员；不会安装驱动。");
        if (s.AutoFullCollection) {
            repairAutomatic = new CheckBox { Text = "保存时修复过期或缺失的自动采集配置（UAC）", AutoSize = true };
            Row(hardware, "修复配置", repairAutomatic);
            autoFull.CheckedChanged += (_, _) => {
                repairAutomatic.Enabled = autoFull.Checked;
                if (!autoFull.Checked) repairAutomatic.Checked = false;
            };
            var status = Hint(hardware, "正在检查自动采集配置…", 10, UiTheme.Ink);
            _ = ReadStatus(status, () => AutomaticCollector.IsReady()
                ? "自动采集配置就绪。"
                : "自动采集需要修复。勾选上方修复选项并保存，完成一次管理员授权。");
        }
        startup.Checked = s.StartWithWindows || s.AutoFullCollection; startup.Enabled = !s.AutoFullCollection;
        autoFull.CheckedChanged += (_, _) => { if (autoFull.Checked) startup.Checked = true; startup.Enabled = !autoFull.Checked; };
        minimized.Checked = s.StartMinimized; Row(hardware, "启动方式", startup); Row(hardware, "", minimized);
        Hint(hardware, "关闭主窗口后留在托盘继续运行。需要完整退出时，使用托盘菜单中的“退出曜屏”。");
        Section(hardware, "高级兼容"); collector.Checked = s.UseCollectorService; Row(hardware, "采集服务", collector); Hint(hardware, "仅供已安装旧版采集服务的电脑使用。通常直接使用主界面的本次运行授权即可。数据是否可读仍取决于硬件及驱动支持。");
        return hardware;
    }
    private async Task ReadStatus(Label label, Func<string> read) {
        string text;
        try { text = await Task.Run(read); }
        catch (Exception ex) { text = "检测失败：" + ex.Message; }
        if (!IsDisposed && !Disposing) label.Text = text;
    }
    private TableLayoutPanel BuildEnvironment() {
        var environment = Page("运行环境", "检查曜屏需要的组件，缺少时按需安装。");
        Section(environment, ".NET 10 · x64");
        var runtimeStatus = UiTheme.Label("正在检测…", 11, UiTheme.Ink); Row(environment, "本机状态", runtimeStatus);
        var runtimeRefresh = UiTheme.Button("重新检测"); runtimeRefresh.Width = 160; Row(environment, "检查组件", runtimeRefresh);
        async Task RefreshRuntime() {
            runtimeRefresh.Enabled = false;
            await ReadStatus(runtimeStatus, RuntimeSetupUi.StatusText);
            if (!IsDisposed && !Disposing) runtimeRefresh.Enabled = true;
        }
        runtimeRefresh.Click += async (_, _) => await RefreshRuntime();
        _ = RefreshRuntime();
        var runtimeSetup = UiTheme.Button("检测 / 安装…"); runtimeSetup.Width = 180;
        runtimeSetup.Click += async (_, _) => {
            runtimeSetup.Enabled = false;
            try { await RuntimeSetupUi.Open(); }
            catch (Exception ex) { if (!IsDisposed && !Disposing) message.Text = ex.Message; }
            finally { if (!IsDisposed && !Disposing) { runtimeSetup.Enabled = true; await RefreshRuntime(); } }
        };
        Row(environment, "安装缺少项", runtimeSetup);
        Hint(environment, "只安装缺少的微软运行时，已有组件会直接复用。点击助手中的安装按钮后，Windows 可能请求管理员授权；不会自动重启电脑。");
        Section(environment, "主程序无法启动时");
        Hint(environment, "请打开发行文件夹中的 PanelDeck.Launcher.exe。它不依赖 .NET 10，会先检查运行环境；组件齐全时直接启动曜屏并退出，不在后台常驻。");
        Hint(environment, "自包含版已附带运行环境，不需要额外安装。精简版需要桌面运行时与 ASP.NET Core 运行时；运行时缺失时无法进入本设置页，因此保留独立启动检查入口。");
        return environment;
    }
    private void RefreshThemeSelection() {
        if (themeEdited || tiles.Count == 0) return;
        SetThemeSelection(controller.Settings.PanelTheme);
    }
    private void RefreshFavorite() {
        if (favorite == null) return;
        favorite.Selected = favorites.Contains(selectedTheme);
        favorite.Text = favorite.Selected ? "★ 已收藏" : "☆ 收藏";
    }
    private void SetThemeSelection(string id) {
        var tile = tiles.FirstOrDefault(t => t.ThemeId == id) ?? tiles[0];
        refreshingTheme = true;
        try { tile.Checked = true; } finally { refreshingTheme = false; }
    }
    private void RefreshPairing() {
        if (pairing == null) return;
        if (pairingImage != null) {
            string? payload = controller.Pairing.IsActive && pairingAddress?.SelectedItem is string url
                ? $"paneldeck:pair:{url}|{pairingCode}" : null;
            if (payload != renderedPairing) {
                renderedPairing = payload;
                pairingImage.Image?.Dispose();
                pairingImage.Image = null;
                if (payload != null) {
                    using var qr = QRCoder.QRCodeGenerator.GenerateQrCode(payload, QRCoder.QRCodeGenerator.ECCLevel.M);
                    using var png = new QRCoder.PngByteQRCode(qr);
                    using var buffer = new MemoryStream(png.GetGraphic(4));
                    using var bitmap = new Bitmap(buffer);
                    pairingImage.Image = new Bitmap(bitmap);
                }
                pairingImage.Visible = payload != null;
            }
        }
        if (!controller.Pairing.IsActive) { pairing.Text = pairingCode.Length == 0 ? "尚未开启配对" : "配对码已使用或已结束"; return; }
        var left = controller.Pairing.RemainingSeconds; pairing.Text = left > 0 ? $"{pairingCode}   {left / 60}:{left % 60:00}" : "配对码已过期";
    }
    private static NumericUpDown Number(int min, int max) => new() { Minimum = min, Maximum = max, Width = 104, BorderStyle = BorderStyle.FixedSingle };
    private static TableLayoutPanel Page(string title, string description) {
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new(0, 0, 12, 20), BackColor = UiTheme.Background };
        grid.SuspendLayout();
        grid.ColumnStyles.Add(new(SizeType.Absolute, 144)); grid.ColumnStyles.Add(new(SizeType.Percent, 100));
        int lastWidth = 0;
        grid.ClientSizeChanged += (_, _) => {
            int width = Math.Max(180, grid.ClientSize.Width - grid.Padding.Horizontal - 4);
            if (width == lastWidth) return;
            lastWidth = width;
            grid.SuspendLayout();
            foreach (var label in grid.Controls.OfType<UiLabel>().Where(label => label.MaximumSize.Width > 0))
                label.MaximumSize = new(width, 0);
            grid.ResumeLayout(true);
        };
        Hint(grid, title, 23, UiTheme.Ink, true); Hint(grid, description); return grid;
    }
    private static void Section(TableLayoutPanel grid, string title) {
        var label = UiTheme.Label(title, 11, UiTheme.Ink, true); label.Margin = new(0, 18, 0, 13); int row = grid.RowCount++; grid.RowStyles.Add(new(SizeType.AutoSize)); grid.Controls.Add(label, 0, row); grid.SetColumnSpan(label, 2);
    }
    private static void Row(TableLayoutPanel grid, string label, Control input) {
        int row = grid.RowCount++; grid.RowStyles.Add(new(SizeType.AutoSize));
        var caption = UiTheme.Label(label, 9.5f, UiTheme.Muted); caption.Margin = new(0, 8, 12, 14); grid.Controls.Add(caption, 0, row);
        // Preserve the designed input width while an initially hidden settings page lays out.
        // TableLayoutPanel can otherwise shrink fixed-width controls to the first tiny cell.
        input.MinimumSize = input is ComboBox or TextBox ? new Size(220, 0) : new Size(input.Width, 0);
        input.Anchor = AnchorStyles.Left | (input is ComboBox or TextBox ? AnchorStyles.Right : AnchorStyles.None); input.Margin = new(0, 4, 0, 13); grid.Controls.Add(input, 1, row);
        if (input is ComboBox or TextBox or NumericUpDown) { input.ForeColor = UiTheme.Ink; input.BackColor = Color.White; }
        if (input is ComboBox combo) { combo.DrawMode = DrawMode.OwnerDrawFixed; combo.ItemHeight = 26; combo.DrawItem += (_, e) => { e.DrawBackground(); var text = e.Index >= 0 ? combo.Items[e.Index]?.ToString() ?? "" : combo.Text; TextRenderer.DrawText(e.Graphics, text, combo.Font, e.Bounds, e.ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis); e.DrawFocusRectangle(); }; }
        if (input is CheckBox check) { check.MaximumSize = new(430, 0); check.ForeColor = UiTheme.Ink; }
    }
    private static UiLabel Hint(TableLayoutPanel grid, string text, float size = 9, Color? color = null, bool bold = false) {
        int row = grid.RowCount++; grid.RowStyles.Add(new(SizeType.AutoSize)); var hint = UiTheme.Label(text, size, color ?? UiTheme.Muted, bold);
        hint.MaximumSize = new(620, 0); hint.Margin = new(0, 2, 0, 12); grid.Controls.Add(hint, 0, row); grid.SetColumnSpan(hint, 2);
        return hint;
    }
    protected override void Dispose(bool disposing) { var font = Font; if (disposing) { controller.Pairing.Close(); timer.Dispose(); pairingImage?.Image?.Dispose(); } base.Dispose(disposing); if (disposing) font.Dispose(); }
    private sealed record FanOption(string Id, string Label) { public override string ToString() => Label; }
}
