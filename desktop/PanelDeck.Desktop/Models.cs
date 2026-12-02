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
public sealed record Snapshot(long Timestamp, string Computer, ScreenDecision Screen,
    string Cpu, string Gpu, Dictionary<string, Metric> Metrics, string? Warning,
    PcState? Pc = null, long SampleAgeMs = 0, int ProtocolVersion = 2, string? PanelTheme = null,
    int FeedbackVersion = 1);

public sealed record PanelThemeOption(string Id, string Name, string Description)
{
    public override string ToString() => Name;
}

public static class PanelThemes
{
    private static readonly Regex PackId = new(@"\A[a-z][a-z0-9-]{0,39}\z", RegexOptions.CultureInvariant);
    public static readonly PanelThemeOption[] All = [
        new("classic", "经典 · 仪表盘", "经典双列仪表，大字读数与清晰分区。"),
        new("material", "Material · 安卓", "柔和配色与圆角卡片。"),
        new("winui", "WinUI · 微软", "清晰分区与细腻描边。"),
        new("flutter", "Flutter · 清新卡片", "轻盈卡片与鲜明重点色。"),
        new("glass", "macOS · 玻璃质感", "半透明层次与柔和光感。"),
        new("editorial", "纸页 · 数据周刊", "暖纸色与章节排版，支持横竖屏重排。"),
        new("ambient", "静夜 · 桌面时钟", "深色背景、大时钟与紧凑读数，支持横竖屏重排。"),
        new("telemetry", "遥测 · 性能座舱", "全宽 CPU / GPU 数据轨道，支持横竖屏重排。"),
        new("studio", "拼贴 · 硬件工作室", "GPU 主卡与非对称信息块，支持横竖屏重排。"),
        new("genshin", "风起 · 元素罗盘", "金色描边与元素刻度，罗盘式时钟，CPU / GPU 命座对称排列，支持横竖屏重排。"),
        new("starrail", "光锥 · 银河时刻", "深空星轨与列车车厢，CPU / GPU 沿轨道逐节展开，支持横竖屏重排。"),
        new("zzz", "街区 · 荧光终端", "黑白高对比街区终端，荧光青柠细线与分段读数，支持横竖屏重排。"),
        new("teyvat", "圣遗物 · 千岩词条", "以勋绩之花作物品图标，CPU 与 GPU 占用率作主词条，温度、风扇与频率分行显示。"),
        new("express", "星穹铁道", "六块碎片分别显示 GPU 占用率、温度、风扇转速、频率、功耗和显存占用率，对应读数有效时节点点亮。"),
        new("interknot", "六分街 · 深夜频道", "奶油色 CRT 和荧光帧率读数，显示连接状态与帧时间。")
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
