using System.Text.Json;

namespace PanelDeck;

// The combined outlook shown at codex-reset.com/zh/ estimates a global reset or
// a new banked reset. Its historical peak hours are NOT a personal reset ETA.
internal sealed class CodexForecast
{
    private const string Endpoint = "https://codex-reset.com/api/forecast";
    private volatile Outlook? latest;

    internal sealed record Outlook(long Updated, double Within24h, double Within48h, int? StartUtc, int? EndUtc)
    {
        internal CodexReading Apply(CodexReading personal, long now) =>
            now - Updated is >= -300 and < 1800
                ? personal with { CodexForecast24h = Within24h, CodexForecast48h = Within48h,
                    CodexPeakStartUtc = StartUtc, CodexPeakEndUtc = EndUtc }
                : personal;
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

        var outlook = Get(root, "reset_outlook");
        var scope = Get(outlook, "scope");
        var timestamp = Get(outlook, "updated_at");
        var probabilities = Get(outlook, "probabilities");
        if (scope.ValueKind != JsonValueKind.String || scope.GetString() != "global_or_new_banked" ||
            timestamp.ValueKind != JsonValueKind.String || !timestamp.TryGetDateTimeOffset(out var at) ||
            Percent(Get(probabilities, "rounded_24h")) is not double day ||
            Percent(Get(probabilities, "rounded_48h")) is not double twoDays || twoDays < day)
            return null;

        var peak = Get(outlook, "time_window");
        var zone = Get(peak, "timezone");
        int? start = Hour(Get(peak, "start_hour")), end = Hour(Get(peak, "end_hour"));
        if (zone.ValueKind != JsonValueKind.String || zone.GetString() != "UTC" ||
            start == null || end == null || start == end) start = end = null;
        return new(at.ToUnixTimeSeconds(), day, twoDays, start, end);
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
