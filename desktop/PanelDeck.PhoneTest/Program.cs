using PanelDeck;
// Phone transport fixture, never connects to real hardware or the running desktop program.
// The phone reaches this loopback-only port via a temporary ADB reverse during testing.
var path = Path.GetFullPath(args[0]);
if (!File.Exists(path)) throw new ArgumentException("Phone fixture requires an existing absolute mode-file path.");
string Mode() { try { return File.ReadAllText(path).Trim(); } catch { return "off"; } }
long started = Environment.TickCount64;
long firstSample = 0;
bool pulseScreen = args.Contains("--pulse-screen");
string? theme = null;
int themeRequests = 0, visits = 0, rejected = 0;
Snapshot Frame() {
    long now = Environment.TickCount64;
    Interlocked.CompareExchange(ref firstSample, now, 0);
    // A short off/on pulse must arrive before the 4s status reply is complete.
    bool off = Mode() == "off" || (pulseScreen && (now - firstSample) is >= 600 and < 2100);
    return new(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), "SYNTHETIC TEST", ScreenPolicy.Decide(off, false),
        "TEST CPU · 合成数据", "TEST GPU · 合成数据", new() {
            ["cpuLoad"] = new("CPU 使用率", "%", 23, "test"), ["cpuTemp"] = new("温度", "°C", 42, "test"),
            ["gpuLoad"] = new("GPU 使用率", "%", 35, "test"), ["gpuTemp"] = new("温度", "°C", 46, "test")
        }, null, new(off, false), PanelTheme: theme);
}
using var packs = new ThemePacks(Path.Combine(Path.GetTempPath(), "PanelDeck-PhoneTest-" + Guid.NewGuid().ToString("N")));
var pairing = new PairingWindow();
if (args.Contains("--pair")) Console.WriteLine("FIXTURE_PAIRING " + pairing.Open());
await using var server = new LanServer("127.0.0.1", 19864, Frame, () => new string('a', 64), pairing, (_, _) => {
    if (args.Contains("--slow-feedback") && Interlocked.Increment(ref visits) == 2) {
        // First visit opens the stream. The next is the initial feedback POST.
        Console.WriteLine("Delaying first feedback by 4000 ms");
        Thread.Sleep(4000);
    }
    Console.WriteLine($"Phone heartbeat after {(Environment.TickCount64 - started) / 1000}s");
}, () => { }, async (selected, initialize) => {
    if (Interlocked.Increment(ref themeRequests) == 1 && args.Contains("--fail-theme-once")) {
        Console.WriteLine("Pausing theme for 3 seconds");
        await Task.Delay(3000);
        throw new IOException("Synthetic first theme persistence failure");
    }
    if (selected == "cobalt" && args.Contains("--reject-cobalt-once") && Interlocked.Exchange(ref rejected, 1) == 0)
        throw new ArgumentException("Synthetic desktop predating cobalt");
    if (!initialize || theme == null) theme = selected;
    return theme;
}, packs, report => Console.WriteLine($"feedback={report.Feedback} interactive={report.Interactive} visible={report.PanelVisible} ack={report.AcknowledgedMode}"));
await server.Start(); Console.WriteLine("PHONE_FIXTURE_READY");
await Task.Delay(Timeout.Infinite);
