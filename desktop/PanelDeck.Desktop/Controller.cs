using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;

namespace PanelDeck;

public sealed class Controller : IDisposable
{
    private volatile Settings settings;
    public Settings Settings => settings;
    public readonly PairingWindow Pairing = new();
    public ThemePacks Themes { get; }
    internal GameSessions Sessions { get; } = new(Path.Combine(Settings.DirectoryPath, "last-game-session.json"));
    private readonly CancellationTokenSource stop = new();
    private LanServer? server;
    private readonly SessionCollector sessionCollector = new();
    private readonly NetworkMonitor networkMonitor = new();
    private readonly SemaphoreSlim settingsGate = new(1, 1);
    private readonly Action<Settings> persist;
    private int authorizing;
    private int configuringAutomatic;
    private readonly SemaphoreSlim collectorGate = new(1, 1);
    private long nextAutomaticAttempt;
    private readonly Func<bool, Task> configureAutomatic;
    private readonly Func<bool> automaticReady;
    private readonly Action<bool> registerStartup;
    public string? AutomaticCollectorNotice { get; private set; }
    private int disposed;
    public bool AuthorizationPending => Volatile.Read(ref authorizing) != 0;
    public bool SessionAuthorized => sessionCollector.IsAuthorized;
    public bool AutomaticallyAuthorized => sessionCollector.IsAutomatic;
    public async Task AuthorizeHardware() {
        await collectorGate.WaitAsync();
        try {
        if (Interlocked.CompareExchange(ref authorizing, 1, 0) != 0) return;
        try { await Task.Run(sessionCollector.Authorize); AutomaticCollectorNotice = null; RequestSample(); }
        finally { Volatile.Write(ref authorizing, 0); }
        } finally { collectorGate.Release(); }
    }
    private Task? monitorTask, samplingTask;
    private readonly SemaphoreSlim sampleRequested = new(0, 1);
    private readonly Func<Settings, CancellationToken, Task<HardwareFrame>>? sampleOverride;
    private volatile HardwareFrame frame = new(0, "CPU", "GPU", new(), [], null);
    private volatile bool dashboardVisible;
    public bool DashboardVisible {
        get => dashboardVisible;
        set { bool previous = dashboardVisible; dashboardVisible = value; if (value && !previous) RequestSample(); }
    }
    private void RequestSample() { if (Volatile.Read(ref disposed) != 0) return; try { if (sampleRequested.CurrentCount == 0) sampleRequested.Release(); } catch (SemaphoreFullException) { } }
    private volatile bool manualOff;
    private readonly DisplayFollowState displayState = new();
    private long phoneSeen = -60000;
    private volatile int phoneBattery = -1;
    private volatile bool phoneCharging;
    private readonly PhonePresence phones = new();
    public string LinkDiagnostics => phones.Describe(Current, Environment.TickCount64);
    private volatile Snapshot snapshot;
    private IReadOnlyList<Reading> readings = Array.Empty<Reading>();
    public Snapshot Current {
        get { var current = snapshot; var theme = Themes.EffectiveTheme(settings.PanelTheme); return current.PanelTheme == theme ? current : current with { PanelTheme = theme }; }
    }
    public IReadOnlyList<Reading> Readings => readings;
    public int PhoneBattery => phoneBattery;
    public bool PhoneCharging => phoneCharging;
    public bool PhoneOnline => Environment.TickCount64 - Interlocked.Read(ref phoneSeen) < 25000;
    public string? Error { get; private set; }
    public string CollectorStatus { get; private set; } = "正在检测采集服务";
    public Controller(Settings value, Func<Settings, CancellationToken, Task<HardwareFrame>>? sampleOverride = null, Action<Settings>? persist = null,
        Func<bool, Task>? configureAutomatic = null, Func<bool>? automaticReady = null, Action<bool>? registerStartup = null,
        ThemePacks? themePacks = null) {
        settings = value;
        Themes = themePacks ?? new ThemePacks();
        this.persist = persist ?? (next => next.Save());
        this.sampleOverride = sampleOverride;
        this.configureAutomatic = configureAutomatic ?? AutomaticCollector.Configure;
        this.automaticReady = automaticReady ?? AutomaticCollector.IsReady;
        this.registerStartup = registerStartup ?? StartupRegistration.Set;
        snapshot = new(0, Environment.MachineName, new("on", "正在启动"), "CPU", "GPU", new(), null,
            new(false, false, false, value.ScreenFollow), PanelTheme: value.PanelTheme);
    }
    public void Auto() { manualOff = false; }
    public void Off() { manualOff = true; }
    public bool DisplayStateAvailable => displayState.Available;
    public void AttachDisplay(bool available, bool displayOffNow) => displayState.Attach(available, displayOffNow);
    public void DisplayChanged(bool off) => displayState.ReportDisplay(off);
    private DisplayFollowSnapshot DisplayStatus(Settings config) => displayState.Read(config.ScreenFollow, config.ScreenOnDelaySeconds);
    public void PowerChanged(bool sleeping) {
        networkMonitor.Reset();
        displayState.ReportPower(sleeping);
        if (sleeping) {
            var state = DisplayStatus(settings); bool manual = manualOff;
            snapshot = snapshot with { Screen = state.Decide(manual), Pc = new(state.Suspended, manual, state.DisplayOff, state.FollowMode) };
        }
    }
    public string[] Addresses() {
        if (Settings.ListenAddress != "0.0.0.0") return [$"http://{Settings.ListenAddress}:{Settings.Port}"];
        return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(n => n.Address)
            .Where(ip => ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && LanServer.IsLocalNetwork(ip))
            .Select(ip => $"http://{ip}:{Settings.Port}").Distinct().ToArray();
    }
    public string PreviewUrl(string? theme = null, bool landscape = false) =>
        $"http://127.0.0.1:{Settings.Port}" + PanelThemes.PreviewPath(theme, landscape, Themes.Contains(theme));
    public async Task<string> ChangePanelTheme(string theme, bool initialize = false) {
        await settingsGate.WaitAsync();
        try {
            if (!PanelThemes.IsKnown(theme)) Themes.Refresh();
            if (!Themes.IsKnown(theme)) throw new ArgumentException("未知面板主题。", nameof(theme));
            if ((initialize && settings.PanelTheme.Length > 0) || settings.PanelTheme == theme) return Themes.EffectiveTheme(settings.PanelTheme);
            var next = settings.Copy(); next.PanelTheme = theme;
            persist(next); settings = next;
            return theme;
        } finally { settingsGate.Release(); }
    }
    private async Task StartServer() {
        await Task.Run(() => Themes.Refresh());
        var next = new LanServer(Settings.ListenAddress, Settings.Port, () => Current, () => Settings.Token, Pairing,
            (battery, charging) => { phoneBattery = battery; phoneCharging = charging; Interlocked.Exchange(ref phoneSeen, Environment.TickCount64); },
            Auto, ChangePanelTheme, Themes, report => {
                long now = Environment.TickCount64;
                var state = DisplayStatus(settings);
                bool previous = CaptureFrames(settings, state, now);
                phones.Update(report, now);
                if (previous != CaptureFrames(settings, state, now)) RequestSample();
            }, (address, decision) => phones.Sent(address, decision, Environment.TickCount64));
        try { await next.Start(); server = next; Error = null; }
        catch { await next.DisposeAsync(); throw; }
    }
    public async Task ApplySettings(Settings next, string? selectedTheme = null) {
        await settingsGate.WaitAsync();
        Volatile.Write(ref configuringAutomatic, 1);
        await collectorGate.WaitAsync();
        try {
        // A settings window may have been open while the phone changed its theme.
        if (selectedTheme != null && !PanelThemes.IsKnown(selectedTheme))
            await Task.Run(() => Themes.Refresh(checkNow: true));
        next.PanelTheme = selectedTheme == null ? settings.PanelTheme : Themes.EffectiveTheme(selectedTheme);
        next.Validate();
        var old = settings;
        bool networkChanged = old.Port != next.Port || old.ListenAddress != next.ListenAddress || server == null;
        if (networkChanged && server != null) { await server.DisposeAsync(); server = null; }
        settings = next;
        try {
            if (networkChanged) await StartServer();
            registerStartup(next.StartWithWindows);
            persist(next);
            // All fallible local operations precede UAC. A cancelled setup restores them.
            // No task is changed until the protected copy is complete and verified.
            if (old.AutoFullCollection != next.AutoFullCollection || (next.AutoFullCollection && !await Task.Run(automaticReady)))
                await configureAutomatic(next.AutoFullCollection);
            if (!next.AutoFullCollection) sessionCollector.StopAutomatic();
            AutomaticCollectorNotice = null;
            Interlocked.Exchange(ref nextAutomaticAttempt, 0);
            RequestSample();
        } catch {
            if (networkChanged && server != null) { await server.DisposeAsync(); server = null; }
            settings = old;
            try { registerStartup(old.StartWithWindows); persist(old); } catch (Exception ex) { DiagnosticLog.Write("settings-rollback", ex); }
            if (networkChanged) try { await StartServer(); } catch (Exception ex) { Error = "连接服务未启动：" + ex.Message; }
            throw;
        }
        } finally { Volatile.Write(ref configuringAutomatic, 0); collectorGate.Release(); settingsGate.Release(); }
    }
    public async Task Start() {
        // An SSE client may connect before the first monitor iteration.
        var initial = DisplayStatus(settings);
        bool initialManualOff = manualOff;
        snapshot = snapshot with { Screen = initial.Decide(initialManualOff), Pc = new(initial.Suspended, initialManualOff, initial.DisplayOff, initial.FollowMode) };
        try { await StartServer(); }
        catch (Exception ex) { Error = "连接服务未启动，请检查设置中的地址和端口：" + ex.Message; }
        monitorTask = Task.Run(async () => {
            string lastMode = ""; bool wasOnline = false;
            HardwareFrame? lastFrame = null;
            bool? lastSuspended = null, lastManual = null, lastDisplay = null, lastWarming = null, lastFollow = null;
            string? lastTheme = null;
            long nextThemeCheck = 0;
            try {
                while (!stop.IsCancellationRequested) {
                    var reading = frame;
                    var config = settings; var state = DisplayStatus(config);
                    bool sleeping = state.Suspended, manual = manualOff, online = PhoneOnline;
                    bool display = state.DisplayOff, warming = state.Warming;
                    var selectedTheme = config.PanelTheme;
                    if (selectedTheme.Length > 0 && !PanelThemes.IsKnown(selectedTheme) && Environment.TickCount64 >= nextThemeCheck) {
                        Themes.Refresh();
                        nextThemeCheck = Environment.TickCount64 + 2000;
                    }
                    var theme = Themes.EffectiveTheme(selectedTheme);
                    var followMode = state.FollowMode;
                    bool follow = state.FollowsDisplay;
                    if (!ReferenceEquals(lastFrame, reading) || lastSuspended != sleeping || lastManual != manual || lastDisplay != display || lastWarming != warming || lastFollow != follow || lastTheme != theme) {
                        snapshot = new(reading.Timestamp, Environment.MachineName, state.Decide(manual), reading.Cpu, reading.Gpu, reading.Metrics, reading.Warning,
                            new PcState(sleeping, manual, display, followMode), PanelTheme: theme);
                        lastFrame = reading; lastSuspended = sleeping; lastManual = manual; lastDisplay = display; lastWarming = warming; lastFollow = follow;
                        lastTheme = theme;
                    }
                    if ((lastMode.Length > 0 && lastMode != snapshot.Screen.Mode) || wasOnline != online) RequestSample();
                    wasOnline = online; lastMode = snapshot.Screen.Mode;
                    await Task.Delay(250, stop.Token);
                }
            } catch (OperationCanceledException) { }
            catch (Exception ex) { DiagnosticLog.Write("activity", ex); Error = "电脑活动检测暂不可用，请重新打开曜屏。"; }
        });
        samplingTask = Task.Run(async () => {
            var legacyService = new LegacyCollectorSource(ct => CollectorService.Read(ct), RequestSample);
            try {
                while (!stop.IsCancellationRequested) {
                    var config = settings; var now = Environment.TickCount64;
                    try {
                        HardwareFrame? next;
                        if (sampleOverride != null) next = await sampleOverride(config, stop.Token);
                        else {
                            next = null;
                            if (config.AutoFullCollection && !sessionCollector.IsAuthorized && Volatile.Read(ref configuringAutomatic) == 0
                                && now >= Interlocked.Read(ref nextAutomaticAttempt) && Interlocked.CompareExchange(ref authorizing, 1, 0) == 0) {
                                Interlocked.Exchange(ref nextAutomaticAttempt, now + 60000);
                                try {
                                    await collectorGate.WaitAsync(stop.Token);
                                    try { if (settings.AutoFullCollection) { sessionCollector.StartAutomatic(); AutomaticCollectorNotice = null; } }
                                    finally { collectorGate.Release(); }
                                }
                                catch (Exception ex) {
                                    DiagnosticLog.Write("automatic-collector", ex);
                                    AutomaticCollectorNotice = "自动完整采集未启动；请在设置中保留开关并重新保存修复，或使用本次授权。";
                                } finally { Volatile.Write(ref authorizing, 0); }
                            }
                            bool session = sessionCollector.IsRunning && sessionCollector.Pipe != null;
                            if (sessionCollector.IsAuthorized) {
                                next = await CollectorService.Read(stop.Token, sessionCollector.Pipe!);
                                stop.Token.ThrowIfCancellationRequested();
                            } else if (config.UseCollectorService && !AuthorizationPending) {
                                next = await legacyService.TryRead(now, stop.Token);
                                stop.Token.ThrowIfCancellationRequested();
                                if (next != null) { sessionCollector.StopBasic(); session = false; }
                            }
                            if (next == null && session && sessionCollector.Pipe is string pipe) {
                                next = await CollectorService.Read(stop.Token, pipe);
                                stop.Token.ThrowIfCancellationRequested();
                            }
                            if (next != null && DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - next.Timestamp < 30000) {
                                CollectorStatus = session ? sessionCollector.IsAuthorized ? "完整采集 · 本次运行已授权" : "基础采集 · 可点击授权完整读取" : "完整采集服务已连接";
                            } else {
                                // Keep native GPU libraries out of the UI/server process. UAC
                                // replaces this basic worker rather than duplicating its drivers.
                                if (!sessionCollector.IsRunning && !AuthorizationPending) sessionCollector.StartBasic();
                                next = sessionCollector.Pipe == null ? null : await CollectorService.Read(stop.Token, sessionCollector.Pipe);
                                if (next == null || DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - next.Timestamp >= 30000) throw new IOException("Collector unavailable");
                                CollectorStatus = sessionCollector.IsAuthorized ? "完整采集 · 本次运行已授权" : "基础采集 · 可点击授权完整读取";
                            }
                        }
                        if (sessionCollector.IsAutomatic) CollectorStatus = "完整采集 · 自动授权";
                        else if (!sessionCollector.IsAuthorized && AutomaticCollectorNotice != null) CollectorStatus += " · 自动授权待修复";
                        if (config.CpuFanId.Length > 0) {
                            var fan = next.Readings.FirstOrDefault(r => r.Type == "Fan" && r.Id == config.CpuFanId);
                            var metrics = new Dictionary<string, Metric>(next.Metrics) { ["cpuFan"] = new("CPU 风扇", "RPM", fan?.Value, fan == null ? null : fan.Hardware + " · " + fan.Name) };
                            next = next with { Metrics = metrics, Warning = fan == null ? "所选 CPU 风扇接口当前不可用。" : SensorSelection.IsProvisionalFanWarning(next.Warning) ? null : next.Warning };
                        }
                        var network = networkMonitor.Sample();
                        bool captureFrames = CaptureFrames(config, DisplayStatus(config), Environment.TickCount64);
                        var fps = FrameRateMonitor.Missing(!config.EnableGameFps ? "帧率监控已关闭" : !captureFrames ? "手机离线 / 面板息屏" : "请在电脑授权完整读取（UAC）");
                        if (sampleOverride == null && sessionCollector.IsAuthorized && sessionCollector.Pipe is string framesPipe)
                            fps = await FrameRatePipe.Read(framesPipe, captureFrames, stop.Token);
                        var networkMetrics = new Dictionary<string, Metric>(next.Metrics) {
                            ["gameFps"] = new(fps.Label, fps.Unit, fps.Value, fps.Source),
                            ["gameFrameTime"] = new("帧时间", "ms", fps.FrameTimeMs, "约 2 秒平均显示帧间隔"),
                            ["gameFpsLow"] = new("1% Low", "FPS", fps.Low1Percent, fps.Value == null ? fps.Source : fps.Low1Percent == null ? "统计中 · 需连续 30 秒显示帧数据" : "最近 30 秒最慢 1% 显示帧平均耗时换算"),
                            ["netDownload"] = new("下载", "B/s", network.Download, network.Source),
                            ["netUpload"] = new("上传", "B/s", network.Upload, network.Source)
                        };
                        // Older installed collectors used core #1 as their fallback average.
                        if (networkMetrics.TryGetValue("cpuClock", out var clock) &&
                            clock.Source?.EndsWith(" · CPU Core #1", StringComparison.Ordinal) == true)
                            networkMetrics["cpuClock"] = SensorSelection.CpuAverageClock(next.Readings, next.Cpu);
                        next = next with { Metrics = networkMetrics };
                        if (Sessions.Recording) Sessions.Append(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), next);
                        frame = next; readings = next.Readings;
                    } catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; }
                    catch (Exception ex) {
                        DiagnosticLog.Write("sampling", ex);
                        if (Sessions.Recording) Sessions.Append(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), null);
                        frame = frame with { Warning = "采集暂不可用，正在重试。电脑状态联动仍在运行。" };
                    }
                    int interval = Current.Screen.Mode == "off" || (!PhoneOnline && !DashboardVisible) ? config.SleepSampleSeconds : config.SampleSeconds;
                    await sampleRequested.WaitAsync(TimeSpan.FromSeconds(interval), stop.Token);
                }
            } catch (OperationCanceledException) { }
        });
    }
    public void Export(string file) => File.WriteAllText(file, JsonSerializer.Serialize(new { snapshot, readings }, new JsonSerializerOptions { WriteIndented = true }));
    private bool CaptureFrames(Settings config, DisplayFollowSnapshot state, long now) =>
        phones.CanCapture(config.EnableGameFps, state.Suspended, manualOff, state.FollowsDisplay && state.DisplayOff, now);

    public void Dispose() {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Pairing.Close(); stop.Cancel();
        try { Task.WaitAll(new[] { monitorTask ?? Task.CompletedTask, samplingTask ?? Task.CompletedTask }, 3000); } catch { }
        if (server != null) try { Task.Run(async () => await server.DisposeAsync()).Wait(4000); } catch { }
        sessionCollector.Dispose();
        try { Sessions.Stop(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()); } catch (Exception ex) { DiagnosticLog.Write("session-save", ex); }
        Themes.Dispose();
        stop.Dispose();
    }
}
