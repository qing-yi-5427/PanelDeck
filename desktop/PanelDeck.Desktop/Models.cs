using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PanelDeck;

public sealed record Reading(string Id, string Hardware, string Kind, string Name, string Type, float? Value);
public sealed record Metric(string Label, string Unit, float? Value, string? Source);
public sealed record ScreenDecision(string Mode, string Reason);
public sealed record PcState(bool Suspended, bool ManualOff, bool DisplayOff = false, string ScreenFollow = ScreenFollowModes.Power);
public sealed record ScreenFollowOption(string Id, string Name, string Description)
{
    public override string ToString() => Name;
}

public static class ScreenFollowModes
{
    public const string Power = "power";
    public const string Display = "display";
    public static readonly ScreenFollowOption[] All = [
        new(Power, "随电脑开关机", "电脑开机且未睡眠 → 手机亮屏；睡眠、关机或断联 → 手机息屏。显示器单独熄灭不影响手机。"),
        new(Display, "随电脑显示器", "在开关机联动的基础上，电脑显示器熄灭时手机也息屏；显示器重新点亮后手机自动亮屏。")
    ];
    public static bool IsKnown(string? id) => All.Any(option => option.Id == id);
    public static string Normalize(string? id) => IsKnown(id) ? id! : Power;
}
// Session-only readings. Keep Unix seconds as integers instead of losing minute
// precision in a float Metric. No login, account or device identifiers go on the wire.
public sealed record CompanionReading(int? KeyboardBattery, int? MouseBattery,
    double? CodexWeeklyUsed, double? CodexFiveHourUsed, long? CodexWeeklyReset, long? CodexFiveHourReset,
    double? CodexForecast24h, double? CodexForecast48h, int? CodexPeakStartUtc, int? CodexPeakEndUtc,
    long? CodexLastGlobalReset, long? CodexGlobalTarget, long? CodexGlobalWindowEnd, bool? CodexGlobalDeadline);

public sealed record Snapshot(long Timestamp, string Computer, ScreenDecision Screen,
    string Cpu, string Gpu, Dictionary<string, Metric> Metrics, string? Warning,
    PcState? Pc = null, long SampleAgeMs = 0, int ProtocolVersion = 2, string? PanelTheme = null,
    int FeedbackVersion = 1, int SampleIntervalMs = 0, CompanionReading? Companion = null)
{
    public static int ExpiryMs(int intervalMs) => Math.Max(20_000, 2 * Math.Clamp(intervalMs, 0, 60_000) + 2_000);
    public int StaleAfterMs => ExpiryMs(SampleIntervalMs);
}

public sealed record PanelThemeOption(string Id, string Name, string Description)
{
    public override string ToString() => Name;
}

public static class PanelThemes
{
    private static readonly Regex PackId = new(@"\A[a-z][a-z0-9-]{0,39}\z", RegexOptions.CultureInvariant);
    public static readonly PanelThemeOption[] All = [
        new("classic", "曜石双擎 · 经典仪表", "黑金双表盘，处理器和显卡一眼对照。"),
        new("material", "花时 · Material", "花瓣帧率与彩色资源卡。"),
        new("winui", "云绸 · WinUI", "蓝色飘带，帧率曲线与双栏读数。"),
        new("flutter", "Flutter · 跃迁", "折纸飞鸟与青粉负载图。"),
        new("petal", "Flutter · 清新卡片", "浅色卡片、明快配色与分区读数。"),
        new("glass", "macOS · 熔光", "暖紫流光和半透明弧形仪表。"),
        new("opal", "macOS · 柔光玻璃", "蓝粉折光、浅色玻璃与双负载环。"),
        new("editorial", "铅印时刻 · 数据周刊", "红黑排印和暖白纸面。"),
        new("ambient", "暮光湖畔 · 静夜", "湖畔日落、大时钟和负载曲线。"),
        new("telemetry", "红线疾驰 · 遥测", "赛车仪表与红色帧率曲线。"),
        new("studio", "拼贴 · 硬件工作室", "深绿显卡主卡、橙白功耗图和暖色拼贴。"),
        new("cobalt", "钴蓝回环 · 立体拼贴", "金属回环与钴蓝、黑白卡片。"),
        new("genshin", "冰之女皇 · 原神", "安娜丝塔夏与冰蓝、金色双表盘。"),
        new("starrail", "三月七 · 崩坏：星穹铁道", "三月七与星轨通票帧率计。"),
        new("zzz", "空洞深潜 · 绝区零", "荧光路线、电视墙和橙蓝终端。"),
        new("teyvat", "千岩牢固 · 原神", "勋绩之花与圣遗物词条。"),
        new("express", "卡芙卡 · 崩坏：星穹铁道", "六枚星魂随显卡数据逐项亮灭。"),
        new("interknot", "六分街 · 绝区零", "六分街录像店与双录像带仪表。")
    ];
    public static bool IsKnown(string? id)
    {
        foreach (var theme in All)
            if (theme.Id == id) return true;
        return false;
    }
    public static bool IsPackId(string? id) => id != null && PackId.IsMatch(id);
    public static string PreviewPath(string? theme = null, bool landscape = false, bool installedPack = false) =>
        "/preview?orientation=" + (landscape ? "landscape" : "portrait") + (IsKnown(theme) || (installedPack && IsPackId(theme)) ? "&theme=" + theme : "");
}

public sealed class Settings
{
    private static readonly object SaveLock = new();
    public string ListenAddress { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 8080;
    public bool StartMinimized { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool AutoFullCollection { get; set; }
    public bool UseCollectorService { get; set; } = true;
    public bool EnableGameFps { get; set; } = true;
    public int SampleSeconds { get; set; } = 2;
    public int SleepSampleSeconds { get; set; } = 15;
    public string CpuFanId { get; set; } = "";
    // Empty until the first phone connects, preserving its existing selection on upgrade.
    public string PanelTheme { get; set; } = "";
    public string[] FavoriteThemes { get; set; } = [];
    public string[] RecentThemes { get; set; } = [];
    public void RememberTheme(string theme)
    {
        RecentThemes = (RecentThemes ?? []).Prepend(PanelTheme).Prepend(theme).Where(PanelThemes.IsPackId).Distinct().Take(6).ToArray();
        PanelTheme = theme;
    }
    public string ScreenFollow { get; set; } = ScreenFollowModes.Power;
    // Seconds to wait after the monitor lights up before the phone is allowed to light.
    public int ScreenOnDelaySeconds { get; set; } = 0;
    public string Token { get; set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    [System.Text.Json.Serialization.JsonIgnore] public string? LoadNotice { get; set; }
    public static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PanelDeck");
    public static string FilePath => Path.Combine(DirectoryPath, "settings.json");
    public static Settings Load()
    {
        try { var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); s.Validate(); return s; }
        catch (FileNotFoundException) { return new(); }
        catch (DirectoryNotFoundException) { return new(); }
        catch (Exception ex) {
            DiagnosticLog.Write("settings-load", ex);
            try { File.Copy(FilePath, FilePath + ".recovery", true); } catch { }
            return new() { LoadNotice = "原设置无法读取，已恢复默认值；请检查连接设置并重新配对。" };
        }
    }
    public void Validate()
    {
        if (AutoFullCollection) StartWithWindows = true;
        CpuFanId ??= "";
        if (!PanelThemes.IsPackId(PanelTheme)) PanelTheme = "";
        FavoriteThemes = (FavoriteThemes ?? []).Where(PanelThemes.IsPackId).Distinct().Take(80).ToArray();
        RecentThemes = (RecentThemes ?? []).Where(PanelThemes.IsPackId).Distinct().Take(6).ToArray();
        ScreenFollow = ScreenFollowModes.Normalize(ScreenFollow);
        ScreenOnDelaySeconds = Math.Clamp(ScreenOnDelaySeconds, 0, 60);
        Port = Math.Clamp(Port, 1024, 65535);
        SampleSeconds = Math.Clamp(SampleSeconds, 1, 10);
        SleepSampleSeconds = Math.Clamp(SleepSampleSeconds, 5, 60);
        if (!System.Net.IPAddress.TryParse(ListenAddress, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) ListenAddress = "0.0.0.0";
        if (Token == null || Token.Length != 64 || !Token.All(Uri.IsHexDigit)) Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    }
    public Settings Copy() => (Settings)MemberwiseClone();
    public void Save()
    {
        lock (SaveLock) {
        Validate(); Directory.CreateDirectory(DirectoryPath);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, FilePath, true);
        }
    }
}

public static class SensorSelection
{
    public static Metric CpuAverageClock(IEnumerable<Reading> readings, string cpu)
    {
        var clocks = readings.Where(r => r.Kind == "Cpu" && r.Hardware == cpu && r.Type == "Clock" &&
            r.Value is > 0 && float.IsFinite(r.Value.Value)).ToList();
        var aggregate = clocks.FirstOrDefault(r => r.Name == "Cores (Average)");
        if (aggregate != null) return new("CPU 平均频率", "MHz", aggregate.Value, cpu + " · " + aggregate.Name);
        var cores = clocks.Where(r => r.Name.StartsWith("CPU Core #", StringComparison.Ordinal) &&
            int.TryParse(r.Name.AsSpan(10), System.Globalization.NumberStyles.None, null, out _)).ToList();
        return new("CPU 平均频率", "MHz", cores.Count > 0 ? (float)cores.Average(r => (double)r.Value!.Value) : null,
            cores.Count > 0 ? cpu + $" · {cores.Count} 个可读核心平均值" : null);
    }

    public const string ProvisionalFanWarning = "CPU 风扇为自动推测的接口，建议与 BIOS 读数核对；可在设置中手动选择。";
    private const string LegacyProvisionalFanWarning = "CPU_FAN 暂按同系列映射使用 Fan #1，建议与 BIOS 读数核对；可手动选择接口。";
    public static bool IsProvisionalFanWarning(string? warning) => warning == ProvisionalFanWarning || warning == LegacyProvisionalFanWarning;

    /// <summary>Picks a finite, non-negative reading by known names on one device. Missing names stay missing.</summary>
    public static Reading? Pick(IEnumerable<Reading> readings, string hardware, string type, params string[] preferredNames)
        => PickKnown(readings, hardware, type, false, preferredNames);

    /// <summary>Temperature sensors may expose zero as an unavailable value; require a positive reading explicitly.</summary>
    public static Reading? PickPositive(IEnumerable<Reading> readings, string hardware, string type, params string[] preferredNames)
        => PickKnown(readings, hardware, type, true, preferredNames);

    private static Reading? PickKnown(IEnumerable<Reading> readings, string hardware, string type, bool requirePositive, string[] preferredNames)
    {
        var candidates = readings.Where(r => r.Hardware == hardware && r.Type == type &&
            r.Value is float value && float.IsFinite(value) && (requirePositive ? value > 0 : value >= 0)).ToList();
        foreach (var name in preferredNames) {
            var hit = candidates.FirstOrDefault(r => r.Name == name);
            if (hit != null) return hit;
        }
        return null;
    }

    /// <summary>Explicit id first, then a CPU-labelled fan, then any non-GPU fan. Fan tachometers may legitimately read zero.</summary>
    public static Reading? PickFan(IEnumerable<Reading> readings, string cpuFanId, bool knownFamilyPin, out bool provisional)
    {
        provisional = false;
        var fans = readings.Where(r => r.Type == "Fan" && !r.Kind.StartsWith("Gpu", StringComparison.Ordinal)).ToList();
        if (cpuFanId.Length > 0) return readings.FirstOrDefault(r => r.Type == "Fan" && r.Id == cpuFanId);
        var named = fans.FirstOrDefault(r => r.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase));
        if (named != null) return named;
        if (knownFamilyPin) {
            var pinned = readings.FirstOrDefault(r => r.Type == "Fan" && r.Id == "/lpc/it8689e/0/fan/0");
            if (pinned != null) { provisional = true; return pinned; }
        }
        var measured = fans.FirstOrDefault(r => r.Value is > 0) ?? fans.FirstOrDefault();
        provisional = measured != null;
        return measured;
    }
}

public static class MetricMath
{
    /// <summary>Percentage of a non-negative part within a positive total. Missing or non-finite inputs stay unknown.</summary>
    public static float? Percent(float? part, float? total)
    {
        if (part is not float used || total is not float capacity ||
            !float.IsFinite(used) || !float.IsFinite(capacity) || used < 0 || capacity <= 0) return null;
        return (float)Math.Clamp((double)used / capacity * 100d, 0d, 100d);
    }
}

public static class ScreenPolicy
{
    public static ScreenDecision Decide(bool suspended, bool manualOff, bool displayOff = false, bool followDisplay = false, bool displayWarming = false)
    {
        if (suspended) return new("off", "电脑正在休眠");
        if (manualOff) return new("off", "已手动息屏，点击自动恢复");
        if (followDisplay && displayOff) return new("off", displayWarming ? "电脑显示器正在点亮，手机稍后亮屏" : "电脑显示器已熄屏");
        return new("on", "电脑已开机，保持亮屏");
    }
}
