using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Xml.Linq;
using PanelDeck;

internal static class AutomaticCollectorTests
{
    public static async Task Run(Action<bool, string> check) {
        var legacy = JsonSerializer.Deserialize<Settings>("{\"StartWithWindows\":true}")!;
        check(!legacy.AutoFullCollection, "Old settings never silently grant persistent elevation");
        var enabled = new Settings { AutoFullCollection = true }; enabled.Validate();
        check(enabled.StartWithWindows && JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(enabled))!.AutoFullCollection,
            "Automatic collection implies normal-user logon startup and survives serialization");

        string sid = AutomaticCollector.UserSid, version = new string('A', 64);
        string exe = Path.Combine(AutomaticCollector.InstallRoot(sid), Guid.NewGuid().ToString("N"), "PanelDeck.exe");
        string xml = AutomaticCollector.TaskXml(sid, exe, version);
        check(AutomaticCollector.ValidTask(xml, sid, version, out var path) && path == exe, "Approved task must target protected per-user collector copy");
        check(!AutomaticCollector.ValidTask(xml, sid, new string('B', 64), out _), "Old collector version cannot silently run after an upgrade");
        foreach (var pair in new[] { ("HighestAvailable", "LeastPrivilege"), ("InteractiveToken", "ServiceAccount"),
            ("--scheduled-collector", "--collector"), ("<Enabled>true", "<Enabled>false"), ("<AllowStartOnDemand>true", "<AllowStartOnDemand>false") })
            check(!AutomaticCollector.ValidTask(xml.Replace(pair.Item1, pair.Item2), sid, version, out _), "Reject altered task: " + pair.Item1);
        check(!AutomaticCollector.ValidTask(AutomaticCollector.TaskXml(sid, Path.Combine(Path.GetTempPath(), "PanelDeck.exe"), version), sid, version, out _),
            "Reject user-writable executable location");
        var doc = XDocument.Parse(xml); XNamespace ns = doc.Root!.Name.Namespace;
        var normalized = XDocument.Parse(xml);
        normalized.Root!.Element(ns + "Settings")!.Element(ns + "Enabled")!.Remove();
        normalized.Root.Element(ns + "Settings")!.Element(ns + "AllowStartOnDemand")!.Remove();
        check(AutomaticCollector.ValidTask(normalized.ToString(), sid, version, out _), "Registered scheduler XML may omit true-valued defaults");
        normalized.Root.Element(ns + "Settings")!.Add(new XElement(ns + "Enabled", "false"));
        check(!AutomaticCollector.ValidTask(normalized.ToString(), sid, version, out _), "Explicit disabled value overrides omitted scheduler defaults");
        var actions = doc.Root.Element(ns + "Actions")!; actions.Add(new XElement(actions.Elements().Single()));
        check(!AutomaticCollector.ValidTask(doc.ToString(), sid, version, out _), "Reject tasks with extra executable actions");
        check(!AutomaticCollector.ValidTask("<invalid", sid, version, out _), "Malformed task is unavailable, never trusted");
        foreach (string bad in new[] { "S-1-5-18", "../task", "S-1-5-21-1-2-3-4 & cmd" }) {
            bool rejected = false; try { AutomaticCollector.TaskName(bad); } catch (ArgumentException) { rejected = true; }
            check(rejected, "Reject non-user or injected task identity: " + bad);
        }
        // Windows validates the real schema without registering, running, or elevating a task.
        dynamic scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        object? folder = null;
        try {
            scheduler.Connect(); folder = scheduler.GetFolder("\\");
            ((dynamic)folder).RegisterTask("PanelDeck.ValidationOnly", xml, 1, sid, null, 3, null);
            check(true, "Windows Task Scheduler validates highest interactive task XML without installation");
        } finally { if (folder != null) Marshal.FinalReleaseComObject(folder); Marshal.FinalReleaseComObject(scheduler); }

        var frame = new HardwareFrame(1, "TEST", "TEST", new(), [], null);
        Settings MakeSettings(bool automatic = false) {
            var socket = new TcpListener(IPAddress.Loopback, 0); socket.Start();
            int port = ((IPEndPoint)socket.LocalEndpoint).Port; socket.Stop();
            return new Settings { ListenAddress = "127.0.0.1", Port = port, AutoFullCollection = automatic, StartWithWindows = automatic };
        }
        var before = MakeSettings(); Settings saved = before.Copy(); bool startup = false; var requests = new List<bool>(); bool ready = false;
        using (var controller = new Controller(before, (_, _) => Task.FromResult(frame), s => saved = s.Copy(),
            v => { requests.Add(v); ready = v; return Task.CompletedTask; }, () => ready, v => startup = v)) {
            var next = before.Copy(); next.AutoFullCollection = true; await controller.ApplySettings(next);
            check(saved.AutoFullCollection && startup && requests.SequenceEqual(new[] { true }), "Enable persists settings and requests exactly one explicit setup");
            await controller.ApplySettings(controller.Settings.Copy());
            check(requests.Count == 1, "Unrelated settings saves do not repeat UAC when registration is current");
            ready = false; await controller.ApplySettings(controller.Settings.Copy(), "studio");
            check(requests.Count == 1 && controller.Current.PanelTheme == "studio", "Theme changes never repair an outdated registration implicitly");
            await controller.ApplySettings(controller.Settings.Copy(), repairAutomatic: true);
            check(requests.Count == 2 && requests[1], "Explicit repair refreshes missing/outdated registration");
            next = controller.Settings.Copy(); next.AutoFullCollection = false; await controller.ApplySettings(next);
            check(!saved.AutoFullCollection && startup && requests.Last() == false, "Disable removes approval while preserving ordinary startup preference");
        }
        var prompt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancel = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        before = MakeSettings(true); before.PanelTheme = "classic";
        using (var controller = new Controller(before, (_, _) => Task.FromResult(frame), _ => { },
            async _ => { prompt.TrySetResult(); await cancel.Task; throw new OperationCanceledException(); }, () => false, _ => { })) {
            var pending = controller.ApplySettings(before.Copy(), "ambient", repairAutomatic: true);
            try {
                await prompt.Task.WaitAsync(TimeSpan.FromSeconds(5));
                check(controller.Current.PanelTheme == "classic", "A draft is not published while the repair prompt is open");
            } finally { cancel.TrySetResult(); }
            try { await pending; throw new Exception("Expected cancellation"); } catch (OperationCanceledException) { }
            check(controller.Current.PanelTheme == "classic", "Cancelled repair never publishes the draft theme");
        }
        check(StartupRegistration.LoginCommand(@"C:\Program Files\PanelDeck") == "\"C:\\Program Files\\PanelDeck\\PanelDeck.exe\" --login",
            "Login command leaves the window choice to the saved startup preference");
        foreach (bool initial in new[] { false, true }) {
            before = MakeSettings(initial); saved = before.Copy(); startup = before.StartWithWindows;
            using var controller = new Controller(before, (_, _) => Task.FromResult(frame), s => saved = s.Copy(),
                _ => throw new OperationCanceledException("synthetic UAC cancellation"), () => true, v => startup = v);
            var next = before.Copy(); next.AutoFullCollection = !initial; next.StartWithWindows = !initial;
            try { await controller.ApplySettings(next); throw new Exception("Expected cancelled setup"); } catch (OperationCanceledException) { }
            check(controller.Settings.AutoFullCollection == initial && saved.AutoFullCollection == initial && startup == before.StartWithWindows,
                "Cancelled " + (initial ? "disable" : "enable") + " restores runtime settings, persisted settings and startup");
        }
        int setups = 0;
        before = MakeSettings();
        using (var controller = new Controller(before, (_, _) => Task.FromResult(frame), _ => throw new IOException("synthetic disk failure"),
            _ => { setups++; return Task.CompletedTask; }, () => false, _ => { })) {
            var next = before.Copy(); next.AutoFullCollection = true;
            try { await controller.ApplySettings(next); throw new Exception("Expected failed save"); } catch (IOException) { }
            check(setups == 0 && !controller.Settings.AutoFullCollection, "Failed local save never installs a privileged task");
        }
        // Content changes, not just assembly version labels, require re-approval.
        var trial = Directory.CreateTempSubdirectory("PanelDeck-Commit-");
        try {
            string configPath = Path.Combine(trial.FullName,"settings.json");
            var initial = MakeSettings();
            initial.PanelTheme = "classic";
            string committed = JsonSerializer.Serialize(initial);
            File.WriteAllText(configPath,committed);
            var stage = new SettingsCommit(configPath);
            var draft = MakeSettings(true);
            stage.Prepare(draft);
            bool restored = false;
            try { stage.Recover(initial,_ => throw new IOException("synthetic rollback failure")); }
            catch (IOException) { }
            check(File.Exists(configPath + ".pending") && File.ReadAllText(configPath) == committed, "A failed startup repair retains the pending marker and last committed settings");
            check(stage.Recover(initial, enabled => restored = !enabled) && restored && !File.Exists(configPath+".pending"),
                "Interrupted settings preparation restores startup from the prior commit");
            await CheckBlockedCommit(trial.FullName);
            bool approved = false;
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var writes = new List<bool>();
            using var isolated = new Controller(initial,(_,_) => Task.FromResult(frame),
                configureAutomatic: async _ => {gate.TrySetResult(); await answer.Task; if (!approved) throw new OperationCanceledException();},
                automaticReady: () => false,registerStartup: enabled => writes.Add(enabled),
                themePacks:new ThemePacks(Path.Combine(trial.FullName,"packs")), settingsFile:configPath);
            await isolated.Start();
            var pendingSave = isolated.ApplySettings(draft,"ambient");
            using var probe = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(3) };
            try {
                await gate.Task.WaitAsync(TimeSpan.FromSeconds(5));
                check(File.ReadAllText(configPath) == committed && File.Exists(configPath+".pending") && writes.Count == 0,
                    "Draft does not change settings or startup while awaiting approval");
                check((await probe.GetAsync($"http://127.0.0.1:{initial.Port}/api/preview")).IsSuccessStatusCode &&
                    (int)(await probe.GetAsync($"http://127.0.0.1:{draft.Port}/api/preview")).StatusCode == 503,
                    "Old port remains live while candidate port refuses draft traffic");
            } finally { answer.TrySetResult(); }
            try { await pendingSave; throw new Exception("Expected cancellation"); } catch (OperationCanceledException) { }
            check(!File.Exists(configPath+".pending") && File.ReadAllText(configPath) == committed && writes.Count==0,
                "Cancellation discards the staged file without a transient startup edit");
            using var occupied = new TcpListener(IPAddress.Loopback,0);
            occupied.Start();
            var conflict = initial.Copy();
            conflict.Port = ((IPEndPoint)occupied.LocalEndpoint).Port;
            try { await isolated.ApplySettings(conflict); throw new Exception("Expected port conflict"); } catch (IOException) { }
            check(isolated.Settings.Port==initial.Port && !File.Exists(configPath+".pending") &&
                (await probe.GetAsync($"http://127.0.0.1:{initial.Port}/api/preview")).IsSuccessStatusCode,
                "A port conflict leaves the previous service available");
            approved = true;
            await isolated.ApplySettings(draft,"ambient");
            check(writes.SequenceEqual(new[]{true}) && !File.Exists(configPath+".pending") &&
                JsonSerializer.Deserialize<Settings>(File.ReadAllText(configPath))?.PanelTheme == "ambient" &&
                (await probe.GetAsync($"http://127.0.0.1:{draft.Port}/api/preview")).IsSuccessStatusCode,
                "Approval commits settings and activates the candidate listener");
        } finally { trial.Delete(true); }

        async Task CheckBlockedCommit(string directory) {
            string file = Path.Combine(directory, "blocked.json");
            var initial = MakeSettings();
            var next = initial.Copy(); next.AutoFullCollection = true;
            var calls = new List<bool>();
            using var preflight = new Controller(initial, (_, _) => Task.FromResult(frame),
                configureAutomatic: value => { calls.Add(value); return Task.CompletedTask; },
                registerStartup: calls.Add, themePacks: new ThemePacks(Path.Combine(directory, "packs")), settingsFile: file);
            string original = JsonSerializer.Serialize(initial);
            File.WriteAllText(file, original);
            async Task VerifyBlocked(string cause) {
                try { await preflight.ApplySettings(next.Copy()); throw new Exception("Expected blocked settings target"); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                check(calls.Count == 0 && !File.Exists(file + ".pending") && !preflight.Settings.AutoFullCollection,
                    cause + " prevents both startup and automatic task edits before prompting");
            }
            File.SetAttributes(file, FileAttributes.ReadOnly);
            try { await VerifyBlocked("Read-only settings"); }
            finally { File.SetAttributes(file, FileAttributes.Normal); }
            foreach (var share in new[] { FileShare.None, FileShare.ReadWrite }) {
                using var locked = File.Open(file, FileMode.Open, FileAccess.Read, share);
                await VerifyBlocked("Settings opened with " + share);
            }
            check(File.ReadAllText(file) == original, "Blocked writes preserve the original settings bytes");

            // Fail either the startup registration itself, or the real File.Move
            // after an injected approval. No task or Run key is changed.
            const string startupFailure = "Simulated startup registration failure";
            foreach (var (wasOn, repair, cancelUndo, failStartup) in new[] {
                (false, false, false, false), (true, false, false, false), (true, true, false, false),
                (false, false, true, false), (true, false, true, false),
                (false, false, false, true), (true, false, false, true)
            }) {
                var saved = MakeSettings(wasOn);
                string committed = JsonSerializer.Serialize(saved);
                File.WriteAllText(file, committed);
                var draft = saved.Copy();
                draft.AutoFullCollection = draft.StartWithWindows = repair || !wasOn;
                bool taskOn = wasOn, startupOn = wasOn;
                int startupCalls = 0;
                calls.Clear();
                FileStream? blocker = null;
                using var instance = new Controller(saved, (_, _) => Task.FromResult(frame),
                    configureAutomatic: value => {
                        calls.Add(value);
                        if (cancelUndo && calls.Count == 2) throw new OperationCanceledException("Simulated rollback cancellation");
                        taskOn = value;
                        return Task.CompletedTask;
                    }, automaticReady: () => false,
                    registerStartup: value => {
                        startupOn = value;
                        startupCalls++;
                        if (failStartup) {
                            if (startupCalls == 1) throw new IOException(startupFailure);
                        } else blocker ??= File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    }, themePacks: new ThemePacks(Path.Combine(directory, "packs")), settingsFile: file);
                try { await instance.ApplySettings(draft, "ambient", repair); throw new Exception("Expected settings commit failure"); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                    if (cancelUndo)
                        check(ex.InnerException is AggregateException { InnerExceptions.Count: 2 } &&
                            ex.Message == instance.AutomaticCollectorNotice && ex.Message.Contains(wasOn ? "已移除" : "仍存在"),
                            "Failed compensation preserves both errors and warns about the possible task state");
                    else if (failStartup)
                        check(ex.Message == startupFailure, "Startup registration failure remains visible after compensation");
                } finally { blocker?.Dispose(); }
                check(File.ReadAllText(file) == committed && instance.Settings == saved && startupCalls == 2 && startupOn == wasOn,
                    "A failed publish restores startup and keeps the old settings and theme");
                check(calls.SequenceEqual(repair ? new[] { true } : new[] { !wasOn, wasOn }) && taskOn == (cancelUndo ? !wasOn : wasOn),
                    "Failed publication reverses only successful toggles, never reconfigures an approved repair");
                check(File.Exists(file + ".pending") == cancelUndo, "An incomplete rollback retains the recovery marker");
                if (cancelUndo)
                    check(new SettingsCommit(file).Recover(saved, value => startupOn = value) && startupOn == wasOn
                        && !File.Exists(file + ".pending") && File.ReadAllText(file) == committed,
                        "Restart recovery preserves the prior commit after cancelled task compensation");
            }
        }
        string fixture = Path.Combine(Path.GetTempPath(), "PanelDeck-AutoTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);
        try {
            foreach (string name in new[] { "PanelDeck.exe", "PanelDeck.dll", "PanelDeck.deps.json", "PanelDeck.runtimeconfig.json", "PanelDeck.PresentMon.dll", "LibreHardwareMonitorLib.dll" })
                File.WriteAllText(Path.Combine(fixture, name), "synthetic");
            string hash = AutomaticCollector.BundleId(fixture);
            File.WriteAllText(Path.Combine(fixture, "settings.json"), "private settings excluded");
            check(hash == AutomaticCollector.BundleId(fixture), "Protected collector bundle excludes user settings and credentials");
            File.AppendAllText(Path.Combine(fixture, "PanelDeck.PresentMon.dll"), "changed");
            check(hash != AutomaticCollector.BundleId(fixture), "Native dependency changes invalidate automatic collector version");
        } finally {
            if (Path.GetDirectoryName(Path.GetFullPath(fixture)) == Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)
                && Path.GetFileName(fixture).StartsWith("PanelDeck-AutoTests-", StringComparison.Ordinal)) Directory.Delete(fixture, true);
        }
    }
}
