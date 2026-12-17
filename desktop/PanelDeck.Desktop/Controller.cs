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
    private PeripheralMonitor? peripherals;
    private CodexMonitor? codex;

    // Only the interactive tray process owns input notifications and Codex.
    internal void StartCompanions()
    {
        try { peripherals ??= new PeripheralMonitor(); }
        catch (Exception ex) { DiagnosticLog.Write("peripherals", ex); }
        try { codex ??= new CodexMonitor(() => PhoneOnline); }
        catch (Exception ex) { DiagnosticLog.Write("codex", ex); }
    }

    private Snapshot PhoneSnapshot()
    {
        var current = Current;
        if (peripherals == null && codex == null) return current;
        var devices = peripherals?.Current;
        var usage = codex?.Current;
        return current with { Companion = new(devices?.KeyboardBattery, devices?.MouseBattery,
            usage?.CodexWeeklyUsed, usage?.CodexFiveHourUsed, usage?.CodexWeeklyReset, usage?.CodexFiveHourReset,
            usage?.CodexForecast24h, usage?.CodexForecast48h, usage?.CodexPeakStartUtc, usage?.CodexPeakEndUtc,
            usage?.CodexLastGlobalReset, usage?.CodexGlobalTarget, usage?.CodexGlobalWindowEnd, usage?.CodexGlobalDeadline) };
    }
    private readonly SemaphoreSlim settingsGate = new(1, 1);
    private readonly Action<Settings> persist;
    private readonly SettingsCommit? stagedSettings;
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
    internal void StartRecording() {
        Sessions.Start(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        RequestSample();
    }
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
        ThemePacks? themePacks = null, string? settingsFile = null) {
        settings = value;
        Themes = themePacks ?? new ThemePacks();
        this.persist = persist ?? (next => {
            if (settingsFile == null) next.Save();
            else {
                var commit = new SettingsCommit(settingsFile);
                commit.Prepare(next); commit.Publish();
            }
        });
        if (persist == null || settingsFile != null) stagedSettings = new(settingsFile ?? Settings.FilePath);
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
    public string[] Addresses() => AddressOptions().All;
    internal (string[] Preferred, string[] All, string[] Ips) AddressOptions() {
        var config = Settings;
        var physical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { foreach (var nic in WindowsNetworkCounters.Read()) physical.Add(nic.Name); }
        catch (System.ComponentModel.Win32Exception) { /* Fall back to all reachable IPv4 addresses. */ }
        var options = new List<(IPAddress Ip, bool Physical, bool Gateway)>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)) {
            var props = adapter.GetIPProperties();
            bool primary = props.GatewayAddresses.Any(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            foreach (var a in props.UnicastAddresses.Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork))
                options.Add((a.Address,physical.Contains(adapter.Name),primary));
        }
        string Url(string ip) => $"http://{ip}:{config.Port}";
        string[] ips = options.Select(o => o.Ip.ToString()).Distinct().ToArray();
        if (config.ListenAddress != "0.0.0.0") return ([Url(config.ListenAddress)],[Url(config.ListenAddress)],ips);
        var sorted = options.Where(o => !IPAddress.IsLoopback(o.Ip) && LanServer.IsLocalNetwork(o.Ip))
            .OrderByDescending(o => o.Physical).ThenByDescending(o => o.Gateway)
            .ThenBy(o => o.Ip.ToString(), StringComparer.Ordinal).DistinctBy(o => o.Ip).ToArray();
        var all = sorted.Select(o => Url(o.Ip.ToString())).ToArray();
        var preferred = sorted.Where(o => o.Physical).Select(o => Url(o.Ip.ToString())).ToArray();
        return (preferred.Length == 0 ? all : preferred, all, ips);
    }
    public string PreviewUrl(string? theme = null, bool landscape = false) =>
        $"http://127.0.0.1:{Settings.Port}" + PanelThemes.PreviewPath(theme, landscape, Themes.Contains(theme));
    public async Task<string> ChangePanelTheme(string theme, bool initialize = false) {
        await settingsGate.WaitAsync();
        try {
            if (!PanelThemes.IsKnown(theme)) Themes.Refresh();
            if (!Themes.IsKnown(theme)) throw new ArgumentException("未知面板主题。", nameof(theme));
            if ((initialize && settings.PanelTheme.Length > 0) || settings.PanelTheme == theme) return Themes.EffectiveTheme(settings.PanelTheme);
            var next = settings.Copy(); next.RememberTheme(theme);
            persist(next); settings = next;
            return theme;
        } finally { settingsGate.Release(); }
    }
    private async Task StartServer() {
        server = await OpenServer(Settings, true);
        Error = null;
    }
    private async Task<LanServer> OpenServer(Settings binding, bool accepting) {
        await Task.Run(() => Themes.Refresh());
        var next = new LanServer(binding.ListenAddress, binding.Port, PhoneSnapshot, () => Settings.Token, Pairing,
            (battery, charging) => { phoneBattery = battery; phoneCharging = charging; Interlocked.Exchange(ref phoneSeen, Environment.TickCount64); },
            Auto, ChangePanelTheme, Themes, report => {
                long now = Environment.TickCount64;
                bool previous = phones.HasVisiblePanel(now);
                phones.Update(report, now);
                if (previous != phones.HasVisiblePanel(now)) RequestSample();
            }, (address, decision) => phones.Sent(address, decision, Environment.TickCount64));
        next.Accepting = accepting;
        try { await next.Start(); return next; }
        catch { await next.DisposeAsync(); throw; }
    }
    public async Task ApplySettings(Settings next, string? selectedTheme = null, bool repairAutomatic = false) {
        await settingsGate.WaitAsync();
        Volatile.Write(ref configuringAutomatic, 1);
        await collectorGate.WaitAsync();
        try {
        // A settings window may have been open while the phone changed its theme.
        if (selectedTheme != null && !PanelThemes.IsKnown(selectedTheme))
            await Task.Run(() => Themes.Refresh(checkNow: true));
        next.RecentThemes = settings.RecentThemes;
        next.PanelTheme = settings.PanelTheme;
        next.RememberTheme(selectedTheme == null ? settings.PanelTheme : Themes.EffectiveTheme(selectedTheme));
        next.Validate();
        var old = settings;
        bool networkChanged = old.Port != next.Port || old.ListenAddress != next.ListenAddress || server == null;
        LanServer? candidate = null;
        bool restartOld = false, startupAttempted = false, stored = false, prepared = false, externalChanged = false;
        bool setup = old.AutoFullCollection != next.AutoFullCollection
            || (repairAutomatic && next.AutoFullCollection && !await Task.Run(automaticReady));
        try {
            if (stagedSettings != null) {
                stagedSettings.Recover(old,registerStartup);
                prepared = true;
                stagedSettings.Prepare(next);
            }
            if (networkChanged) {
                // Two bindings sharing the local preview port cannot coexist. For
                // different ports leave the current service live during approval.
                if (server != null && old.Port == next.Port) {
                    restartOld = true;
                    await server.DisposeAsync(); server = null;
                }
                candidate = await OpenServer(next, false);
            }
            // Custom stores may not support staging. Preserve their preflight and rollback.
            if (stagedSettings == null) { stored = true; persist(next); }
            if (setup) {
                await configureAutomatic(next.AutoFullCollection);
                externalChanged = true;
            }
            startupAttempted = true;
            registerStartup(next.StartWithWindows);
            stagedSettings?.Publish();
        } catch (Exception saveError) {
            if (candidate != null) try { await candidate.DisposeAsync(); } catch (Exception ex) { DiagnosticLog.Write("candidate-stop", ex); }
            // A late sharing violation or a failed startup write can still occur
            // after approval. Reverse a completed toggle, never a repair or a
            // cancelled prompt. Leave the recovery marker if compensation fails.
            Exception? taskRollbackError = null;
            if (externalChanged && old.AutoFullCollection != next.AutoFullCollection) {
                try { await configureAutomatic(old.AutoFullCollection); }
                catch (Exception ex) {
                    taskRollbackError = ex;
                    AutomaticCollectorNotice = old.AutoFullCollection
                        ? "设置未保存，自动采集任务可能已移除。请重试关闭，或勾选修复并保存以保留自动采集。"
                        : "设置未保存，自动采集任务可能仍存在。请重新启用并保存后，再按需关闭。";
                }
            }
            try {
                if (startupAttempted) registerStartup(old.StartWithWindows);
                if (prepared && taskRollbackError == null) stagedSettings!.Discard();
            } catch (Exception ex) {
                DiagnosticLog.Write("startup-rollback", ex);
                old.LoadNotice = "启动项恢复失败，重启曜屏后会再次尝试。";
            }
            if (stored) try { persist(old); } catch (Exception ex) { DiagnosticLog.Write("settings-rollback", ex); }
            if (restartOld) try { await StartServer(); } catch (Exception ex) { Error = "连接服务未启动：" + ex.Message; }
            if (taskRollbackError != null)
                throw new IOException(AutomaticCollectorNotice, new AggregateException(saveError, taskRollbackError));
            throw;
        }
        settings = next;
        if (candidate != null) {
            var previous = server;
            server = candidate; candidate.Accepting = true; Error = null;
            if (previous != null) try { await previous.DisposeAsync(); } catch (Exception ex) { DiagnosticLog.Write("previous-stop",ex); }
        }
        if (!next.AutoFullCollection) sessionCollector.StopAutomatic();
        if (setup || repairAutomatic) {
            AutomaticCollectorNotice = null;
            Interlocked.Exchange(ref nextAutomaticAttempt, 0);
        }
        RequestSample();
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
                    var screen = state.Decide(manual);
                    int intervalMs = SampleInterval(config, screen) * 1000;
                    if (snapshot.SampleIntervalMs != intervalMs || !ReferenceEquals(lastFrame, reading) || lastSuspended != sleeping || lastManual != manual || lastDisplay != display || lastWarming != warming || lastFollow != follow || lastTheme != theme) {
                        if (snapshot.SampleIntervalMs > intervalMs) RequestSample();
                        snapshot = new(reading.Timestamp, Environment.MachineName, screen, reading.Cpu, reading.Gpu, reading.Metrics, reading.Warning,
                            new PcState(sleeping, manual, display, followMode), PanelTheme: theme, SampleIntervalMs: intervalMs);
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
                                    AutomaticCollectorNotice = "自动完整采集未启动。请在“采集与运行”勾选修复并保存，或使用本次授权。";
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
                        var state = DisplayStatus(config);
                        string? paused = phones.CaptureBlocker(config.EnableGameFps, state.Suspended, manualOff,
                            state.FollowsDisplay && state.DisplayOff, Environment.TickCount64);
                        var fps = FrameRateMonitor.Missing(paused ?? "请在电脑授权完整读取（UAC）");
                        if (sampleOverride == null && sessionCollector.IsAuthorized && sessionCollector.Pipe is string framesPipe) {
                            var result = await FrameRatePipe.Read(framesPipe, paused == null, stop.Token);
                            if (paused == null) fps = result;
                        }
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
                    int interval = SampleInterval(config, Current.Screen);
                    await sampleRequested.WaitAsync(TimeSpan.FromSeconds(interval), stop.Token);
                }
            } catch (OperationCanceledException) { }
        });
    }
    public void Export(string file) => File.WriteAllText(file, JsonSerializer.Serialize(new { snapshot, readings }, new JsonSerializerOptions { WriteIndented = true }));
    private int SampleInterval(Settings config, ScreenDecision screen) =>
        DashboardVisible || Sessions.Recording || (screen.Mode != "off" && phones.HasVisiblePanel(Environment.TickCount64))
            ? config.SampleSeconds : config.SleepSampleSeconds;
    public void Dispose() {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Pairing.Close(); stop.Cancel();
        try { Task.WaitAll(new[] { monitorTask ?? Task.CompletedTask, samplingTask ?? Task.CompletedTask }, 3000); } catch { }
        if (server != null) try { Task.Run(async () => await server.DisposeAsync()).Wait(4000); } catch { }
        peripherals?.Dispose();
        codex?.Dispose();
        sessionCollector.Dispose();
        try { Sessions.Stop(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()); } catch (Exception ex) { DiagnosticLog.Write("session-save", ex); }
        Themes.Dispose();
        stop.Dispose();
    }
}
