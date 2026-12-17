using Microsoft.Win32;
using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;

namespace PanelDeck;

internal sealed record CodexReading(double? CodexWeeklyUsed = null, double? CodexFiveHourUsed = null,
    long? CodexWeeklyReset = null, long? CodexFiveHourReset = null,
    double? CodexForecast24h = null, double? CodexForecast48h = null,
    int? CodexPeakStartUtc = null, int? CodexPeakEndUtc = null,
    long? CodexLastGlobalReset = null, long? CodexGlobalTarget = null,
    long? CodexGlobalWindowEnd = null, bool? CodexGlobalDeadline = null)
{
    internal static readonly CodexReading Empty = new();

    internal CodexReading At(long now)
    {
        // Never report the previous period as the current one, or assume a reset gave 0%.
        var value = CodexWeeklyReset <= now ? this with { CodexWeeklyUsed = null, CodexWeeklyReset = null } : this;
        return CodexFiveHourReset <= now ? value with { CodexFiveHourUsed = null, CodexFiveHourReset = null } : value;
    }

    // account/rateLimits/read, https://developers.openai.com/codex/app-server/
    // Window order depends on the subscription. Ignore model and review buckets.
    internal static CodexReading Parse(JsonElement result)
    {
        static JsonElement Get(JsonElement element, string key) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var v) ? v : default;

        var limits = Get(Get(result, "rateLimitsByLimitId"), "codex");
        if (limits.ValueKind != JsonValueKind.Object) limits = Get(result, "rateLimits");
        var id = Get(limits, "limitId");
        if (id.ValueKind == JsonValueKind.String && id.GetString() != "codex") return Empty;

        var reading = Empty;
        foreach (string key in new[] { "primary", "secondary" })
        {
            var window = Get(limits, key);
            var duration = Get(window, "windowDurationMins");
            var used = Get(window, "usedPercent");
            var reset = Get(window, "resetsAt");
            if (duration.ValueKind != JsonValueKind.Number || !duration.TryGetInt32(out int minutes) ||
                used.ValueKind != JsonValueKind.Number || !used.TryGetDouble(out double percent) ||
                percent is < 0 or > 100) continue;
            long? time = reset.ValueKind == JsonValueKind.Number && reset.TryGetInt64(out long seconds) &&
                seconds is > 0 and <= 253402300799 ? seconds : null;
            reading = minutes switch
            {
                10080 => reading with { CodexWeeklyUsed = percent, CodexWeeklyReset = time },
                300 => reading with { CodexFiveHourUsed = percent, CodexFiveHourReset = time },
                _ => reading
            };
        }
        return reading;
    }
}

// Run in the interactive desktop only. Authentication stays inside the user's Codex CLI.
// The public outlook runs separately from account queries and never receives account data.
internal sealed class CodexMonitor : IDisposable
{
    private sealed record Sample(CodexReading Reading, long At);
    private volatile Sample? sample;
    private readonly CodexForecast forecast = new();
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;

    internal CodexMonitor(Func<bool>? active = null)
    {
        worker = Task.Run(() => Task.WhenAll(Poll(active, stop.Token), forecast.Poll(active, stop.Token)));
    }

    internal CodexReading Current
    {
        get
        {
            var last = sample;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var personal = last != null && now - last.At is >= 0 and < 300 ? last.Reading.At(now) : CodexReading.Empty;
            return forecast.Apply(personal, now);
        }
    }

    private async Task Poll(Func<bool>? active, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (active != null && !active())
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), token);
                    continue;
                }
                int delay = 120;
                try
                {
                    string? exe = FindExecutable();
                    var value = exe == null ? CodexReading.Empty : await Query(exe, token);
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    sample = new(value, now);
                    foreach (long? reset in new[] { value.CodexWeeklyReset, value.CodexFiveHourReset })
                        if (reset > now && reset - now < delay) delay = (int)(reset.Value - now) + 1;
                }
                // CLI absent, offline or incompatible. Never log an RPC response or CLI output.
                catch (Exception) when (!token.IsCancellationRequested) { }
                await Task.Delay(TimeSpan.FromSeconds(delay), token);
            }
        }
        catch (Exception) when (token.IsCancellationRequested) { }
    }

    private static string? FindExecutable()
    {
        if (!OperatingSystem.IsWindows()) return null;
        using var user = WindowsIdentity.GetCurrent();
        if (user.IsSystem || new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator)) return null;

        // Store releases bundle a native CLI which need not be on the desktop's PATH.
        // Never run a shell, a .cmd wrapper or anything from the current directory.
        using var packages = Registry.CurrentUser.OpenSubKey(
            @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
        foreach (var name in packages?.GetSubKeyNames() ?? [])
        {
            if (!name.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith("__2p2nqsd0c76g0", StringComparison.OrdinalIgnoreCase)) continue;
            using var package = packages!.OpenSubKey(name);
            if (package?.GetValue("PackageRootFolder") is string folder)
            {
                string bundled = Path.Combine(folder, "app", "resources", "codex.exe");
                if (File.Exists(bundled)) return bundled;
            }
        }
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string standalone = Path.Combine(home, ".local", "bin", "codex.exe");
        if (File.Exists(standalone)) return standalone;
        string npm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "npm", "node_modules", "@openai", "codex");
        bool arm = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64;
        string vendor = Path.Combine("vendor", (arm ? "aarch64" : "x86_64") + "-pc-windows-msvc", "codex", "codex.exe");
        string native = Path.Combine(npm, "node_modules", "@openai", "codex-win32-" + (arm ? "arm64" : "x64"), vendor);
        if (File.Exists(native)) return native;
        string legacy = Path.Combine(npm, vendor);
        return File.Exists(legacy) ? legacy : null;
    }

    private static async Task<CodexReading> Query(string exe, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var process = Process.Start(new ProcessStartInfo(exe, "app-server")
        {
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System),
            CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        }) ?? throw new IOException();
        void Terminate()
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
        using var registration = timeout.Token.Register(Terminate);
        try
        {
            process.BeginErrorReadLine();
            var input = process.StandardInput;
            input.AutoFlush = true;
            await input.WriteLineAsync("""{"method":"initialize","id":1,"params":{"clientInfo":{"name":"paneldeck","title":"PanelDeck","version":"1.0.0"}}}""");
            await Reply(1);
            await input.WriteLineAsync("""{"method":"initialized"}""");
            await input.WriteLineAsync("""{"method":"account/rateLimits/read","id":2}""");
            var value = CodexReading.Parse(await Reply(2));
            input.Close();
            await process.WaitForExitAsync(timeout.Token);
            return value;
        }
        finally { Terminate(); }

        async Task<JsonElement> Reply(int expected)
        {
            while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
            {
                using var message = JsonDocument.Parse(line);
                var root = message.RootElement;
                if (root.TryGetProperty("method", out _) || !root.TryGetProperty("id", out var id) ||
                    id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var n) || n != expected) continue;
                if (!root.TryGetProperty("result", out var result)) throw new IOException();
                return result.Clone();
            }
            throw new EndOfStreamException();
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        _ = worker.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
    }
}
