using PanelDeck;

var settings = new Settings();
Reading Clock(string name, float? value) => new(name, "CPU", "Cpu", name, "Clock", value);
var clockFixture = new[] { Clock("CPU Core #1", 4200), Clock("CPU Core #2", 2200), Clock("Bus Speed", 100), Clock("CPU Core #3", null) };
if (SensorSelection.CpuAverageClock(clockFixture, "CPU").Value != 3200 ||
    SensorSelection.CpuAverageClock(clockFixture.Append(Clock("Cores (Average)", 2900)), "CPU").Value != 2900 ||
    SensorSelection.CpuAverageClock([Clock("Bus Speed", 100)], "CPU").Value != null)
    throw new Exception("CPU frequency must use a real aggregate or average only usable core clocks");
Console.WriteLine("PASS average CPU clock uses the official aggregate or the readable cores");
int passed = 0;
void Check(string name, string expected, ScreenDecision actual)
{
    if (actual.Mode != expected) throw new Exception($"{name}: expected {expected}, got {actual.Mode}");
    Console.WriteLine("PASS " + name); passed++;
}
Check("Awake PC keeps screen on", "on", ScreenPolicy.Decide(false, false));
Check("Sleeping PC turns screen off", "off", ScreenPolicy.Decide(true, false));
Check("Manual screen off", "off", ScreenPolicy.Decide(false, true));
Check("Sleep wins over all overrides", "off", ScreenPolicy.Decide(true, true));
Check("Display sleep is ignored in power mode", "on", ScreenPolicy.Decide(false, false, true, false));
Check("Display sleep turns the screen off in display mode", "off", ScreenPolicy.Decide(false, false, true, true));
Check("A lit display keeps the screen on in display mode", "on", ScreenPolicy.Decide(false, false, false, true));
Check("Sleep keeps priority in display mode", "off", ScreenPolicy.Decide(true, false, true, true));
if (ScreenPolicy.Decide(false, false, true, true).Reason != "电脑显示器已熄屏") throw new Exception("Display-follow reason is missing");
if (ScreenPolicy.Decide(false, false, true, true, true).Reason != "电脑显示器正在点亮，手机稍后亮屏") throw new Exception("Display warm-up reason is missing");
Check("Warm-up delay is ignored in power mode", "on", ScreenPolicy.Decide(false, false, true, false, true));
settings.SampleSeconds = 900; settings.Token = "invalid"; settings.ScreenFollow = "unknown"; settings.Validate();
if (settings.SampleSeconds != 10 || settings.Token.Length != 64 || settings.ScreenFollow != ScreenFollowModes.Power) throw new Exception("Invalid persisted settings were accepted");
var followRoundTrip = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(new Settings { ScreenFollow = ScreenFollowModes.Display }))!;
if (followRoundTrip.ScreenFollow != ScreenFollowModes.Display) throw new Exception("Screen-follow mode did not survive settings serialization");
var delaySettings = new Settings { ScreenOnDelaySeconds = 999 }; delaySettings.Validate();
if (delaySettings.ScreenOnDelaySeconds != 60) throw new Exception("Screen-on delay was not clamped");
delaySettings.ScreenOnDelaySeconds = -5; delaySettings.Validate();
if (delaySettings.ScreenOnDelaySeconds != 0) throw new Exception("Negative screen-on delay was not clamped");
var delayRoundTrip = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(new Settings { ScreenOnDelaySeconds = 7 }))!;
if (delayRoundTrip.ScreenOnDelaySeconds != 7) throw new Exception("Screen-on delay did not survive settings serialization");
passed += 3;
Console.WriteLine($"PASS Settings validation: {passed + 1} checks");

// Integration checks use an ephemeral loopback port and synthetic readings only.
void Assert(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); }
DisplayFollowStateTests.Run(Assert);
PeripheralTests.Run(Assert);
CodexMonitorTests.Run(Assert);
var legacy = System.Text.Json.JsonSerializer.Deserialize<Settings>("""
{"Brightness":65,"IdleMinutes":10,"DimSeconds":30,"LockSeconds":60,"Serial":"old-phone","AdbPath":"old-adb","Port":8081,"Token":"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"}
""")!;
legacy.Validate();
var migrated = System.Text.Json.JsonSerializer.Serialize(legacy);
Assert(legacy.Port == 8081 && legacy.Token == new string('A', 64), "Legacy config preserves paired endpoint and token");
Assert(legacy.ScreenFollow == ScreenFollowModes.Power, "Config without a screen-follow mode keeps the original behaviour");
Assert(legacy.ScreenOnDelaySeconds == 0, "Config without a screen-on delay keeps the immediate behaviour");
Assert(!migrated.Contains("Brightness") && !migrated.Contains("IdleMinutes") && !migrated.Contains("AdbPath") && !migrated.Contains("Serial"), "Legacy brightness, activity and USB settings are no longer saved");

// Sensor selection is pure, so integrated-GPU fallbacks are covered without hardware.
var sensors = new List<Reading> {
    new("1", "GPU", "GpuAmd", "GPU VR SoC", "Temperature", 59),
    new("2", "GPU", "GpuAmd", "GPU Core", "Temperature", 0),
    new("3", "GPU", "GpuAmd", "GPU Core", "Power", 11),
    new("4", "GPU", "GpuAmd", "GPU SoC", "Power", 2),
    new("5", "Other", "GpuAmd", "GPU Core", "Temperature", 70),
    new("6", "Board", "Motherboard", "Fan #1", "Fan", 1200),
    new("7", "Board", "Motherboard", "Fan #2", "Fan", 800),
};
Assert(SensorSelection.PickPositive(sensors, "GPU", "Temperature", "GPU Core", "GPU Hot Spot", "GPU VR SoC")?.Name == "GPU VR SoC", "Integrated GPU temperature falls back to the SoC sensor");
Assert(SensorSelection.Pick(sensors, "GPU", "Power", "GPU Package", "GPU Board", "GPU Core", "GPU SoC")?.Name == "GPU Core", "APU GPU power uses the GPU Core sensor");
Assert(SensorSelection.Pick(sensors, "GPU", "Power", "GPU Package", "GPU SoC")?.Name == "GPU SoC", "Preferred GPU power names win over the fallback");
Assert(SensorSelection.Pick(sensors, "Other", "Temperature", "GPU Core")?.Name == "GPU Core", "Sensors are matched by their own hardware device");
bool provisionalFan = false;
Assert(SensorSelection.PickFan(sensors, "", false, out provisionalFan)?.Name == "Fan #1" && provisionalFan, "Fan auto-detection falls back to the first motherboard fan");
Assert(SensorSelection.PickFan(sensors, "7", false, out provisionalFan)?.Name == "Fan #2" && !provisionalFan, "Explicit fan id wins without being provisional");
var cpuNamed = sensors.Append(new Reading("8", "Board", "Motherboard", "CPU Fan", "Fan", 1500)).ToList();
Assert(SensorSelection.PickFan(cpuNamed, "", false, out provisionalFan)?.Name == "CPU Fan" && !provisionalFan, "CPU-labelled fan is preferred without being provisional");
Assert(SensorSelection.PickFan(new[] { new Reading("9", "Board", "Motherboard", "DIMM #0", "Temperature", 53) }, "", false, out _) == null, "No fan sensors yields no fan");
Assert(MetricMath.Percent(2288, 4096) is float vram && Math.Abs(vram - 55.859375f) < 0.001f, "VRAM percentage derives from used and total");
Assert(MetricMath.Percent(null, 4096) == null && MetricMath.Percent(2288, 0) == null, "Missing usage or zero capacity yields no percentage");
Assert(MetricMath.Percent(0, 4096) == 0f, "Known idle VRAM usage is zero percent");
Assert(MetricMath.Percent(5000, 4096) == 100f, "VRAM percentage is clamped to 100");
Assert(MetricMath.Percent(-1, 4096) == null, "Negative VRAM usage yields no percentage");
Assert(MetricMath.Percent(float.PositiveInfinity, 4096) == null && MetricMath.Percent(1, float.PositiveInfinity) == null && MetricMath.Percent(float.NaN, 4096) == null, "Non-finite VRAM inputs stay unknown");
Assert(MetricMath.Percent(float.MaxValue, float.MaxValue) == 100f, "Large finite VRAM values retain their ratio");
var idleSensors = new[] {
    new Reading("used", "GPU", "GpuAmd", "GPU Memory Used", "SmallData", 0),
    new Reading("total", "GPU", "GpuAmd", "GPU Memory Total", "SmallData", 4096),
    new Reading("power", "GPU", "GpuAmd", "GPU Core", "Power", 0),
    new Reading("socPower", "GPU", "GpuAmd", "GPU SoC", "Power", 2),
};
Assert(SensorSelection.Pick(idleSensors, "GPU", "SmallData", "GPU Memory Used")?.Value == 0f, "Zero VRAM usage never selects the capacity sensor");
Assert(SensorSelection.Pick(idleSensors, "GPU", "Power", "GPU Core", "GPU SoC")?.Value == 0f, "Known idle GPU power keeps its preferred source");
var partialMemory = new[] { new Reading("used", "GPU", "GpuAmd", "GPU Memory Used", "SmallData", 2288) };
Assert(SensorSelection.Pick(partialMemory, "GPU", "SmallData", "GPU Memory Total") == null, "Missing capacity never falls back to usage");
var unrelatedSensors = new[] {
    new Reading("shared", "GPU", "GpuIntel", "D3D Shared Memory Used", "SmallData", 300),
    new Reading("vramTemp", "GPU", "GpuNvidia", "GPU Memory Junction", "Temperature", 90),
    new Reading("pinPower", "GPU", "GpuNvidia", "12VHPWR Pin 1", "Power", 15),
    new Reading("invalid", "GPU", "GpuNvidia", "GPU Package", "Power", float.PositiveInfinity),
};
Assert(SensorSelection.Pick(unrelatedSensors, "GPU", "SmallData", "GPU Memory Used") == null && SensorSelection.Pick(unrelatedSensors, "GPU", "SmallData", "GPU Memory Total") == null, "Shared-memory counters do not impersonate a VRAM pair");
Assert(SensorSelection.PickPositive(unrelatedSensors, "GPU", "Temperature", "GPU Core", "GPU Hot Spot", "GPU VR SoC") == null, "VRAM temperature does not impersonate GPU temperature");
Assert(SensorSelection.Pick(unrelatedSensors, "GPU", "Power", "GPU Package", "GPU Core") == null, "Invalid or unrelated power sensors stay unknown");
Assert(LanServer.IsLocalNetwork(System.Net.IPAddress.Parse("192.168.1.10")), "LAN address accepted");
Assert(!LanServer.IsLocalNetwork(System.Net.IPAddress.Parse("8.8.8.8")), "Public address rejected");
long fakeTime = 1000;
var timedWindow = new PairingWindow(() => fakeTime);
var expiring = timedWindow.Open(); fakeTime += 300000;
Assert(!timedWindow.Redeem(expiring) && !timedWindow.IsActive, "Pairing expires on monotonic time");
var window = new PairingWindow();
var oneTimeCode = window.Open();
Assert(!window.Redeem("00000000"), "Wrong pairing code rejected");
Assert(window.Redeem(oneTimeCode) && !window.Redeem(oneTimeCode), "Pairing code single use");
var closed = window.Open(); window.Close(); Assert(!window.Redeem(closed), "Closed pairing window rejects code");
var exhausted = window.Open(); for (int i = 0; i < 20; i++) window.Redeem("00000000");
Assert(!window.Redeem(exhausted), "Pairing attempt limit enforced");
var code = window.Open();
var token = new string('a', 64);
var frame = new Snapshot(100, "TEST", new("on", "testing"), "CPU", "GPU", new(), null, new(false, false));
int holds = 0, reports = 0;
PhoneReport? receivedPhone = null;
await using var server = new LanServer("127.0.0.1", 0, () => frame, () => token, window, (_, _) => Interlocked.Increment(ref reports), () => Interlocked.Increment(ref holds), (theme, initialize) => {
    frame = frame with { PanelTheme = theme }; return Task.FromResult(theme);
}, phoneReport: phone => receivedPhone = phone);
await server.Start();
using var client = new HttpClient { BaseAddress = new Uri(server.Address), Timeout = TimeSpan.FromSeconds(5) };
await ThemePackTests.Run(frame, token, Assert);
var panelRoot = Path.Combine(AppContext.BaseDirectory, "panel");
foreach (string filename in Directory.EnumerateFiles(panelRoot, "*", SearchOption.AllDirectories)) {
    string path = Path.GetRelativePath(panelRoot, filename).Replace('\\', '/');
    var mime = Path.GetExtension(path) switch {
        ".css" => "text/css", ".js" => "text/javascript", ".woff2" => "font/woff2",
        ".webp" => "image/webp", ".png" => "image/png", ".jpg" => "image/jpeg",
        _ => null
    };
    if (mime == null) continue;
    using var resource = await client.GetAsync("/" + path);
    byte[] actual = await resource.Content.ReadAsByteArrayAsync();
    Assert(resource.IsSuccessStatusCode && resource.Content.Headers.ContentType?.MediaType == mime &&
        actual.Length > 0 && actual.SequenceEqual(File.ReadAllBytes(filename)), "Panel asset matches bytes and MIME " + path);
}
Assert((await client.GetAsync("/skins/unknown.js")).StatusCode == System.Net.HttpStatusCode.NotFound,
    "Preview does not serve arbitrary theme scripts");
foreach (var theme in new[] { "editorial", "ambient", "telemetry", "studio" }) {
    using var style = await client.GetAsync("/layout-" + theme + ".css");
    Assert(style.IsSuccessStatusCode && style.Content.Headers.ContentType?.MediaType == "text/css" &&
        (await style.Content.ReadAsStringAsync()).Contains("data-theme=\"" + theme + "\""), "Local preview serves " + theme + " layout");
}
foreach (var theme in new[] { "teyvat", "express", "interknot" }) {
    using var style = await client.GetAsync("/game-" + theme + ".css");
    var artwork = "game-" + theme + "-art.webp";
    Assert(style.IsSuccessStatusCode && style.Content.Headers.ContentType?.MediaType == "text/css" &&
        (await style.Content.ReadAsStringAsync()).Contains(artwork), "Game theme references its bundled artwork: " + theme);
    using var image = await client.GetAsync("/" + artwork);
    Assert(image.IsSuccessStatusCode && image.Content.Headers.ContentType?.MediaType == "image/webp" &&
        image.Content.Headers.ContentLength > 0, "Local preview serves artwork: " + artwork);
}
Assert((await client.GetAsync("/api/phone/snapshot")).StatusCode == System.Net.HttpStatusCode.Unauthorized, "Snapshot requires token");
Assert((await client.PostAsync("/api/phone/hold", null)).StatusCode == System.Net.HttpStatusCode.Unauthorized, "Control requires token");
Assert((await client.PostAsync("/api/phone/theme", null)).StatusCode == System.Net.HttpStatusCode.Unauthorized, "Theme changes require pairing token");
Assert(PanelThemes.PreviewPath().Contains("orientation=portrait") && !PanelThemes.PreviewPath().Contains("theme="), "Dashboard preview follows saved phone theme at portrait ratio");
Assert(!PanelThemes.PreviewPath("<script>").Contains("theme="), "Preview rejects unknown theme IDs");
foreach (var path in new[] { "/preview", "/preview.js", "/preview.css", "/network.css", "/companion.css" }) Assert((await client.GetAsync(path)).IsSuccessStatusCode, "Preview resource available: " + path);
using var paired = await client.PostAsync("/api/pair", new StringContent(System.Text.Json.JsonSerializer.Serialize(new { code }), System.Text.Encoding.UTF8, "application/json"));
Assert(paired.IsSuccessStatusCode && (await paired.Content.ReadAsStringAsync()).Contains(token), "HTTP pairing exchanges code for token");
using var invalidJson = await client.PostAsync("/api/pair", new StringContent("{broken", System.Text.Encoding.UTF8, "application/json"));
Assert(invalidJson.StatusCode == System.Net.HttpStatusCode.BadRequest, "Invalid pairing JSON rejected");
using var tooBig = await client.PostAsync("/api/pair", new StringContent(new string('x', 2048), System.Text.Encoding.UTF8, "application/json"));
Assert(tooBig.StatusCode == System.Net.HttpStatusCode.RequestEntityTooLarge, "Oversized pairing request rejected");
client.DefaultRequestHeaders.Authorization = new("Bearer", token);
using var badTheme = await client.PostAsync("/api/phone/theme", new StringContent("{\"theme\":\"../../bad\"}", System.Text.Encoding.UTF8, "application/json"));
Assert(badTheme.StatusCode == System.Net.HttpStatusCode.BadRequest && frame.PanelTheme == null, "Invalid theme cannot alter saved selection");
using var malformedTheme = await client.PostAsync("/api/phone/theme", new StringContent("{broken", System.Text.Encoding.UTF8, "application/json"));
Assert(malformedTheme.StatusCode == System.Net.HttpStatusCode.BadRequest, "Malformed theme payload is rejected");
using var themeResponse = await client.PostAsync("/api/phone/theme", new StringContent("{\"theme\":\"glass\",\"initialize\":true}", System.Text.Encoding.UTF8, "application/json"));
Assert(themeResponse.IsSuccessStatusCode && (await themeResponse.Content.ReadAsStringAsync()).Contains("glass"), "Authenticated phone theme returns canonical value");
Assert((await client.GetAsync("/api/phone/snapshot")).IsSuccessStatusCode, "Authenticated snapshot works");
Assert(Snapshot.ExpiryMs(0) == 20000 && Snapshot.ExpiryMs(10000) == 22000 &&
    Snapshot.ExpiryMs(60000) == 122000 && Snapshot.ExpiryMs(int.MaxValue) == 122000, "Bounded active and idle sample expiry");
using (var catalog = await client.GetAsync("/api/themes")) {
    Assert(catalog.IsSuccessStatusCode && catalog.Headers.ETag != null, "Catalog provides a stable validator");
    using var conditional = new HttpRequestMessage(HttpMethod.Get, "/api/themes");
    conditional.Headers.IfNoneMatch.Add(catalog.Headers.ETag!);
    using var unchanged = await client.SendAsync(conditional);
    Assert((int)unchanged.StatusCode == 304 && (await unchanged.Content.ReadAsByteArrayAsync()).Length == 0, "Unchanged catalog has no body");
}
int previousReports = reports;
await client.PostAsync("/api/phone/status?battery=77&charging=1", null);
Assert(reports == previousReports + 1, "Phone heartbeat is acknowledged");
Assert(receivedPhone is { Feedback: false, Battery: 77 }, "Legacy heartbeats keep the PC policy without claiming handset capabilities");
var phones = new PhonePresence();
phones.Update(receivedPhone!, 1000);
Assert(phones.HasVisiblePanel(1000), "A legacy phone uses the online fallback for sampling");
Assert(phones.CanCapture(true, false, false, false, 1000) && !phones.CanCapture(true, false, false, true, 1000), "Legacy capture follows the configured PC screen policy");
await client.PostAsync("/api/phone/status?battery=71&charging=1&feedback=1&interactive=1&visible=0&wake=1&ack=on&version=2.11.0", null);
Assert(receivedPhone is { Feedback: true, Interactive: true, PanelVisible: false, WakeAllowed: true, AcknowledgedMode: "on", Version: "2.11.0" }, "Phone status reports negotiated capabilities and its observed state");
phones.Update(receivedPhone!, 2000);
Assert(!phones.HasVisiblePanel(2000), "A hidden panel does not keep hardware sampling active");
Assert(phones.CaptureBlocker(true,false,false,false,2000)?.Contains("回到面板") == true, "Hidden panel offers a precise recovery instruction");
Assert(!phones.CanCapture(true, false, false, false, 2000), "Background panel pauses FPS even if the device remains interactive");
phones.Update(receivedPhone! with { PanelVisible = true, Interactive = false }, 3000);
Assert(!phones.CanCapture(true, false, false, false, 3000), "Locked phone does not request FPS");
phones.Update(receivedPhone! with { PanelVisible = true, Interactive = true, DisplayState = 1 }, 3500);
Assert(!phones.CanCapture(true, false, false, false, 3500), "An off display pauses FPS even while Android still considers the device interactive");
phones.Update(receivedPhone! with { PanelVisible = true, Address = "another" }, 4000);
Assert(phones.HasVisiblePanel(4001) && !phones.CanCapture(false, false, false, false, 4001) && !phones.HasVisiblePanel(29000),
    "Fresh visible panels request hardware sampling even with FPS disabled, then expire");
Assert(phones.CanCapture(true, false, false, false, 4001) && !phones.CanCapture(true, false, false, false, 29000), "Another visible phone keeps FPS active only while its heartbeat is fresh");
frame = frame with { Companion = new(0, 100, 42.5, null, 1797783181, null, 13, 24, 4, 7, 1797780000, 1797790000, 1797793600, false) };
using var snap = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync("/api/phone/snapshot"));
var companion = snap.RootElement.GetProperty("companion");
Assert(companion.EnumerateObject().Count() == 14
    && companion.GetProperty("codexLastGlobalReset").GetInt64() == 1797780000
    && companion.GetProperty("codexGlobalTarget").GetInt64() == 1797790000
    && companion.GetProperty("codexGlobalWindowEnd").GetInt64() == 1797793600
    && !companion.GetProperty("codexGlobalDeadline").GetBoolean() && companion.GetProperty("keyboardBattery").GetInt32() == 0
    && companion.GetProperty("codexForecast24h").GetDouble() == 13 && companion.GetProperty("codexPeakEndUtc").GetInt32() == 7
    && companion.GetProperty("mouseBattery").GetInt32() == 100
    && companion.GetProperty("codexWeeklyUsed").GetDouble() == 42.5
    && companion.GetProperty("codexWeeklyReset").GetInt64() == 1797783181
    && companion.GetProperty("codexFiveHourUsed").ValueKind == System.Text.Json.JsonValueKind.Null,
    "Phone receives only optional device and usage readings and the public forecast");
Assert(!snap.RootElement.TryGetProperty("brightness", out _), "PC protocol does not override phone brightness");
Assert(snap.RootElement.GetProperty("feedbackVersion").GetInt32() == 1, "New PC advertises support for device feedback without changing protocol 2");
Assert(snap.RootElement.GetProperty("sampleAgeMs").GetInt64() > 20000, "Sample age is computed on PC, independent of phone clock");
Assert(snap.RootElement.GetProperty("staleAfterMs").GetInt32() == frame.StaleAfterMs, "Synchronized stale threshold reaches phone");
Assert(snap.RootElement.GetProperty("pc").GetProperty("screenFollow").GetString() == ScreenFollowModes.Power, "Snapshot carries the screen-follow mode");
Assert(!snap.RootElement.GetProperty("pc").GetProperty("displayOff").GetBoolean(), "Snapshot carries the display power state");
await client.PostAsync("/api/phone/hold", null); Assert(holds == 1, "Authenticated hold request delivered once");
using var request = new HttpRequestMessage(HttpMethod.Get, "/api/phone/events");
using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
using var deadline = new CancellationTokenSource(4000);
var first = await reader.ReadLineAsync(deadline.Token);
Assert(first != null && first.StartsWith("data: ") && first.Contains("\"pc\""), "SSE carries PC power state");
frame = frame with { Screen = new("off", "testing off"), Pc = new(true, false) };
string? line;
do { line = await reader.ReadLineAsync(deadline.Token); } while (line != null && !line.Contains("testing off"));
Assert(line != null, "SSE delivers state transition without reconnect");
frame = frame with { Companion = frame.Companion! with { CodexFiveHourUsed = 0, CodexFiveHourReset = 1797783081 } };
do { line = await reader.ReadLineAsync(deadline.Token); } while (line != null && !line.Contains("\"codexFiveHourReset\":1797783081"));
Assert(line != null && line.Contains("\"codexFiveHourUsed\":0"), "SSE delivers quota-only updates without changing hardware sample age");
frame = frame with { Screen = new("off", "display test"), Pc = new(false, false, true, ScreenFollowModes.Display) };
do { line = await reader.ReadLineAsync(deadline.Token); } while (line != null && !line.Contains("display test"));
Assert(line != null && line.Contains("\"displayOff\":true") && line.Contains("\"screenFollow\":\"display\""), "SSE delivers the display state and follow mode");
frame = frame with { PanelTheme = "studio" };
do { line = await reader.ReadLineAsync(deadline.Token); } while (line != null && !line.Contains("studio"));
Assert(line != null, "SSE delivers a theme change even without a new hardware sample");
frame = frame with { SampleIntervalMs = 60000 };
do { line = await reader.ReadLineAsync(deadline.Token); } while (line != null && !line.Contains("\"staleAfterMs\":122000"));
Assert(line != null && line.Contains("\"sampleIntervalMs\":60000"), "Freshness policy changes reach SSE without a new hardware sample");
Assert((await client.GetStringAsync("/api/preview")).Contains("studio"), "Browser preview and phone snapshot share the saved theme");
Assert(reports >= 2, "Authenticated requests report phone presence");
token = new string('b', 64);
Assert((await client.GetAsync("/api/phone/snapshot")).StatusCode == System.Net.HttpStatusCode.Unauthorized, "Old token rejected after rotation");
Console.WriteLine("LAN integration checks passed; no hardware or phone was accessed.");
