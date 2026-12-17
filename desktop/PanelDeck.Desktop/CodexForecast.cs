using System.Text.Json;

namespace PanelDeck;

// The combined outlook shown at codex-reset.com/zh/ estimates a global reset or
// a new banked reset. Its historical peak hours are NOT a personal reset ETA.
internal sealed class CodexForecast
{
    private const string Endpoint = "https://codex-reset.com/api/forecast";
    private volatile Outlook? latest;

    internal sealed record Announcement(long Target, long End, bool Deadline);
    internal sealed record Outlook(long? Updated, double? Within24h, double? Within48h, int? StartUtc, int? EndUtc,
        long? GlobalUpdated, long? LastGlobal, Announcement? Window)
    {
        private static bool Fresh(long? timestamp, long now) => now - timestamp is >= -300 and < 1800;

        internal CodexReading Apply(CodexReading personal, long now)
        {
            if (Fresh(Updated, now))
                personal = personal with { CodexForecast24h = Within24h, CodexForecast48h = Within48h,
                    // Keep the old fields for phones still running 2.13.0.
                    CodexPeakStartUtc = StartUtc, CodexPeakEndUtc = EndUtc };
            if (!Fresh(GlobalUpdated, now)) return personal;
            var active = Window?.End > now ? Window : null;
            return personal with { CodexLastGlobalReset = LastGlobal, CodexGlobalTarget = active?.Target,
                CodexGlobalWindowEnd = active?.End, CodexGlobalDeadline = active?.Deadline };
        }
    }

    internal CodexReading Apply(CodexReading personal, long now) => latest?.Apply(personal, now) ?? personal;

    internal static Outlook? Parse(JsonElement root)
    {
        static JsonElement Get(JsonElement element, string key) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var v) ? v : default;
        static double? Percent(JsonElement element) =>
            element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out double p) && p is >= 0 and <= 100 ? p : null;
        static int? Hour(JsonElement element) =>
            element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int h) && h is >= 0 and <= 23 ? h : null;

        static long? Time(JsonElement obj, string key)
        {
            var value = Get(obj, key);
            if (value.ValueKind != JsonValueKind.String || !value.TryGetDateTimeOffset(out var time)) return null;
            var raw = value.GetString()!;
            // Zone-less timestamps would silently use the Windows machine's local offset.
            if (!raw.EndsWith('Z') && !(raw.Length >= 6 && raw[^6] is '+' or '-' && raw[^3] == ':')) return null;
            return time.ToUnixTimeSeconds() > 0 ? time.ToUnixTimeSeconds() : null;
        }

        // The combined outlook also includes banked resets. Only the top-level
        // global history and dated official commitments can supply calendar dates.
        var updated = Time(root, "updated_at");
        var last = Time(root, "last_reset_at");
        if (last > updated) last = null;
        Announcement? announcement = null;
        var signal = Get(root, "official_signal");
        if (updated is long asOf && Get(signal, "signal_type").ToString() == "dated_commitment" &&
            Time(signal, "at") is long published && published <= asOf && !(last >= published))
        {
            var window = Get(signal, "window");
            if (window.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                window = Get(root, "teased_window");
            var kind = Get(window, "target_kind").ToString();
            if (Time(window, "start_at") is long startAt && Time(window, "end_at") is long endAt &&
                Time(window, "target_at") is long target && endAt > asOf && endAt > startAt &&
                target >= startAt && target <= endAt && target >= published &&
                (kind == "center" || (kind == "deadline" && target == endAt)))
                announcement = new(target, endAt, kind == "deadline");
        }

        var outlook = Get(root, "reset_outlook");
        var probabilities = Get(outlook, "probabilities");
        if (Get(outlook, "scope").ToString() != "global_or_new_banked" ||
            Time(outlook, "updated_at") is not long at ||
            Percent(Get(probabilities, "rounded_24h")) is not double day ||
            Percent(Get(probabilities, "rounded_48h")) is not double twoDays || twoDays < day)
            return updated != null && (last != null || announcement != null)
                ? new(null, null, null, null, null, updated, last, announcement) : null;

        var peak = Get(outlook, "time_window");
        var zone = Get(peak, "timezone");
        int? start = Hour(Get(peak, "start_hour")), end = Hour(Get(peak, "end_hour"));
        if (zone.ValueKind != JsonValueKind.String || zone.GetString() != "UTC" ||
            start == null || end == null || start == end) start = end = null;
        return new(at, day, twoDays, start, end, updated, last, announcement);
    }

    internal async Task Poll(Func<bool>? active, CancellationToken token)
    {
        using var http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, ActivityHeadersPropagator = null
        }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 256 * 1024 };
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (active != null && !active())
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), token);
                    continue;
                }
                try
                {
                    using var response = JsonDocument.Parse(await http.GetByteArrayAsync(Endpoint, token));
                    if (Parse(response.RootElement) is { } outlook) latest = outlook;
                }
                catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
                {
                    // Short interruptions can reuse the previous result until its independent expiry.
                }
                await Task.Delay(TimeSpan.FromMinutes(10), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }
}
