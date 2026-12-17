using PanelDeck;
using System.Text.Json;

internal static class CodexMonitorTests
{
    internal static void Run(Action<bool, string> check)
    {
        static CodexReading Read(string json)
        {
            using var doc = JsonDocument.Parse(json);
            return CodexReading.Parse(doc.RootElement);
        }

        var both = Read("""
            {
              "rateLimits":{"limitId":"codex_other","primary":{"windowDurationMins":300,"usedPercent":99}},
              "rateLimitsByLimitId":{
                "codex":{"primary":{"windowDurationMins":300,"usedPercent":0,"resetsAt":2000000000},
                         "secondary":{"windowDurationMins":10080,"usedPercent":40.5,"resetsAt":2000100000}},
                "codex_other":{"primary":{"windowDurationMins":10080,"usedPercent":1}}
              }
            }
            """);
        check(both == new CodexReading(40.5, 0, 2000100000, 2000000000),
            "Codex uses the account bucket, used percentages and Unix reset seconds");
        check(both.At(2000000000) == new CodexReading(40.5, null, 2000100000) &&
              both.At(2000100000) == CodexReading.Empty,
            "Each Codex reading expires at its own reset without assuming zero");
        check(Read("""
            {"rateLimits":{"primary":{"usedPercent":100,"windowDurationMins":10080,"resetsAt":null},"secondary":null}}
            """) == new CodexReading(100), "Codex primary can be a weekly-only window without an ETA");
        check(Read("""
            {"rateLimits":{"primary":{"usedPercent":37,"windowDurationMins":10080,"resetsAt":2000100000},
                           "secondary":{"usedPercent":12,"windowDurationMins":300,"resetsAt":2000000000}}}
            """) == new CodexReading(37, 12, 2000100000, 2000000000),
            "Codex window order does not decide duration");
        check(Read("""
            {"rateLimits":{"primary":{"usedPercent":1,"windowDurationMins":15},
                           "secondary":{"usedPercent":101,"windowDurationMins":10080}}}
            """) == CodexReading.Empty &&
              Read("""{"rateLimits":{"limitId":"other","primary":{"usedPercent":30,"windowDurationMins":10080}}}""") == CodexReading.Empty &&
              Read("""{"rateLimits":{"primary":{"usedPercent":"10","windowDurationMins":300},"secondary":false}}""") == CodexReading.Empty &&
              Read("""{"rateLimitsByLimitId":null}""") == CodexReading.Empty,
            "Codex missing, unrelated or malformed windows never masquerade as account usage");

        static CodexForecast.Outlook? ReadForecast(string json)
        {
            using var doc = JsonDocument.Parse(json);
            return CodexForecast.Parse(doc.RootElement);
        }
        const string forecast = """
            {"probabilities":{"rounded_24h":9,"rounded_48h":16},
             "reset_outlook":{"scope":"global_or_new_banked","updated_at":"2026-12-17T00:00:00.000Z",
              "probabilities":{"rounded_24h":13,"rounded_48h":24},
              "time_window":{"timezone":"UTC","start_hour":22,"end_hour":1}}}
            """;
        long now = new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        var outlook = ReadForecast(forecast)!;
        check(outlook.Apply(both, now) == new CodexReading(40.5, 0, 2000100000, 2000000000, 13, 24, 22, 1),
            "Public outlook uses combined probabilities and UTC peak hours without replacing personal resets");
        check(outlook.Apply(CodexReading.Empty, now + 1799).CodexForecast24h == 13 &&
              outlook.Apply(both, now + 1800) == both && outlook.Apply(both, now - 301) == both,
            "Public outlook works without Codex and expires independently of personal readings");
        check(ReadForecast(forecast.Replace("UTC", "EST")) is { Within48h: 24, StartUtc: null, EndUtc: null } &&
              ReadForecast(forecast.Replace("global_or_new_banked", "other")) == null &&
              ReadForecast(forecast.Replace(":24", ":124")) == null && ReadForecast("{}") == null,
            "Unknown zones, mismatched scope and invalid forecast probabilities are not displayed");
        const string dated = """
            {"updated_at":"2026-12-17T00:00:00Z","last_reset_at":"2026-12-12T04:00:02Z",
             "official_signal":{"signal_type":"dated_commitment","at":"2026-12-16T23:00:00Z",
              "window":{"start_at":"2026-12-17T00:00:00Z","target_at":"2026-12-17T00:10:00Z",
                        "end_at":"2026-12-17T00:15:00Z","target_kind":"center"}}}
            """;
        var announced = ReadForecast(dated)!;
        var shown = announced.Apply(both, now);
        check(shown.CodexLastGlobalReset == now - 5 * 86400 + 14402 && shown.CodexGlobalTarget == now + 600 &&
            shown.CodexGlobalWindowEnd == now + 900 && shown.CodexGlobalDeadline == false &&
            shown.CodexWeeklyReset == both.CodexWeeklyReset && shown.CodexForecast24h == null,
            "Global dates work independently of the probability model and personal resets");
        check(announced.Apply(both, now + 601).CodexGlobalTarget.HasValue &&
              announced.Apply(both, now + 900).CodexGlobalTarget == null && announced.Apply(both, now + 1800) == both,
            "Await confirmation until window closes, then hide expired or stale events");
        check(ReadForecast(dated.Replace("center","deadline").Replace("00:10:00Z","00:15:00Z"))!
            .Apply(both, now).CodexGlobalDeadline == true, "Official deadline uses the announced end");
        foreach (var invalid in new[] { dated.Replace("center","deadline"), dated.Replace("00:10:00Z","00:20:00Z"),
            dated.Replace("00:10:00Z","00:10:00"), dated.Replace("dated_commitment","hint"),
            dated.Replace("2026-12-12T04:00:02Z","2026-12-16T23:30:00Z") })
            check(ReadForecast(invalid)!.Apply(both, now).CodexGlobalTarget == null,
                "No countdown for vague, superseded, ambiguous or inconsistent windows");
    }
}
