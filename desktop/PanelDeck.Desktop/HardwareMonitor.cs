using LibreHardwareMonitor.Hardware;
using System.Security.Principal;
using System.Runtime.CompilerServices;

namespace PanelDeck;

public sealed class HardwareMonitor : IDisposable
{
    private readonly Computer computer;
    private readonly bool elevated;
    private readonly ConditionalWeakTable<ISensor, Reading> sensorMetadata = new();
    public IReadOnlyList<Reading> Readings { get; private set; } = Array.Empty<Reading>();
    public string Cpu { get; private set; } = "CPU";
    public string Gpu { get; private set; } = "GPU";
    public string? Warning { get; private set; }
    public HardwareMonitor(bool allowPrivileged = true) {
        using var identity = WindowsIdentity.GetCurrent();
        elevated = allowPrivileged && new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        computer = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = elevated };
        computer.Open();
    }
    public Dictionary<string, Metric> Sample(string cpuFanId)
    {
        var readings = new List<Reading>(Readings.Count);
        var errors = new List<string>();
        void Visit(IHardware h)
        {
            try { h.Update(); }
            catch (Exception ex) { errors.Add(h.Name + ": " + ex.GetType().Name); return; }
            foreach (var s in h.Sensors)
            {
                // Only the current reading is displayed. LHM otherwise retains a day of history
                // for every sensor, including sensors that are not shown on the phone.
                s.ValuesTimeWindow = TimeSpan.Zero;
                float? value = s.Value;
                if (value.HasValue && !float.IsFinite(value.Value)) value = null;
                // Unprivileged low-level CPU reads can return plausible-looking zeroes.
                if (h.HardwareType == HardwareType.Cpu && s.SensorType != SensorType.Load && !elevated) value = null;
                if (h.HardwareType == HardwareType.Cpu && (s.SensorType == SensorType.Temperature || s.SensorType == SensorType.Power || s.SensorType == SensorType.Clock) && value <= 0) value = null;
                var metadata = sensorMetadata.GetValue(s, static sensor => new(sensor.Identifier.ToString(), sensor.Hardware.Name, sensor.Hardware.HardwareType.ToString(), sensor.Name, sensor.SensorType.ToString(), null));
                readings.Add(metadata with { Value = value });
            }
            foreach (var sub in h.SubHardware) Visit(sub);
        }
        foreach (var h in computer.Hardware) Visit(h);
        Readings = readings;
        Cpu = readings.FirstOrDefault(x => x.Kind == "Cpu")?.Hardware ?? "CPU";
        var gpu = readings.FirstOrDefault(x => x.Kind == "GpuNvidia") ?? readings.FirstOrDefault(x => x.Kind.StartsWith("Gpu"));
        Gpu = gpu?.Hardware ?? "GPU";
        Reading? GpuPick(string type, params string[] names) => SensorSelection.Pick(readings, Gpu, type, names);
        Reading? Pick(string kind, string type, params string[] names) => names.Select(name => readings.FirstOrDefault(x => x.Kind == kind && x.Type == type && x.Name == name && x.Value.HasValue)).FirstOrDefault(x => x != null);
        Reading? G(string type, params string[] names) => names.Select(name => readings.FirstOrDefault(x => x.Hardware == Gpu && x.Type == type && x.Name == name && x.Value.HasValue)).FirstOrDefault(x => x != null);
        Metric M(string label, string unit, Reading? r, float factor = 1) => new(label, unit, r?.Value * factor, r == null ? null : r.Hardware + " · " + r.Name);
        // Integrated GPUs usually expose used/total small data instead of a percentage sensor.
        Metric VramLoad() {
            var load = G("Load", "GPU Memory");
            if (load != null) return M("显存使用率", "%", load);
            var used = SensorSelection.Pick(readings, Gpu, "SmallData", "GPU Memory Used");
            var total = SensorSelection.Pick(readings, Gpu, "SmallData", "GPU Memory Total");
            var percent = MetricMath.Percent(used?.Value, total?.Value);
            return new("显存使用率", "%", percent, percent == null ? null : Gpu + " · GPU Memory Used / Total");
        }
        var physicalMemory = readings.Where(x => x.Kind == "Memory" && x.Hardware == "Total Memory").ToList();
        Reading? Ram(string name) => physicalMemory.FirstOrDefault(x => x.Name == name);
        // Upstream's B650E AORUS ELITE AX ICE table maps channel 0 to CPU_FAN.
        // This SMBIOS variant includes an extra X and is not recognized upstream.
        // Keep this family-based inference visible and allow the user to override it.
        bool knownFamilyPin = cpuFanId.Length == 0 && computer.Hardware.Any(h => h.HardwareType == HardwareType.Motherboard && h.Name.Contains("B650E AORUS ELITE X AX ICE", StringComparison.OrdinalIgnoreCase));
        var cpuFan = SensorSelection.PickFan(readings, cpuFanId, knownFamilyPin, out bool provisionalFan);
        var result = new Dictionary<string, Metric>
        {
            ["cpuLoad"] = M("CPU 使用率", "%", Pick("Cpu", "Load", "CPU Total")),
            ["cpuTemp"] = M("CPU 温度", "°C", Pick("Cpu", "Temperature", "Core (Tctl/Tdie)", "Core (Tdie)", "CPU Package")),
            ["cpuPower"] = M("CPU 封装功耗", "W", Pick("Cpu", "Power", "Package", "CPU Package")),
            ["cpuClock"] = M("CPU 平均频率", "MHz", Pick("Cpu", "Clock", "Cores (Average)", "CPU Core #1")),
            ["cpuFan"] = M(provisionalFan ? "CPU 风扇（暂定）" : "CPU 风扇", "RPM", cpuFan),
            ["gpuLoad"] = M("GPU 使用率", "%", G("Load", "GPU Core")),
            ["gpuTemp"] = M("GPU 核心温度", "°C", GpuPick("Temperature", "GPU Core", "GPU Hot Spot", "GPU Temperature", "GPU VR SoC", "GPU SoC")),
            ["gpuPower"] = M("GPU 功耗", "W", GpuPick("Power", "GPU Package", "GPU Board", "GPU Core", "GPU Power", "GPU SoC")),
            ["gpuClock"] = M("GPU 核心频率", "MHz", G("Clock", "GPU Core")),
            ["gpuFan"] = M("GPU 风扇 1", "RPM", G("Fan", "GPU Fan 1", "GPU")),
            ["ramLoad"] = M("物理内存使用率", "%", Ram("Memory")),
            ["ramUsed"] = M("物理内存已用", "GB", Ram("Memory Used")),
            ["vramLoad"] = VramLoad(),
            ["vramUsed"] = M("显存已用", "GB", G("SmallData", "GPU Memory Used"), 1f / 1024),
        };
        bool anyFan = readings.Any(x => x.Type == "Fan" && !x.Kind.StartsWith("Gpu"));
        Warning = errors.Count > 0 ? string.Join("；", errors) : !elevated ? "基础采集：点击“授权完整读取（UAC）”读取 CPU 温度、功耗与主板风扇。本次运行只需授权一次。" :
            result["cpuTemp"].Value == null ? "CPU 温度不可用，请检查 PawnIO 驱动。" : provisionalFan ? "CPU 风扇为自动推测的接口，建议与 BIOS 读数核对；可在设置中手动选择。" :
            cpuFan != null ? null : !anyFan ? "本机未提供可读的主板风扇传感器（迷你主机或笔记本常见），其余读数不受影响。" : "请选择实际的 CPU 风扇接口。";
        return result;
    }
    public void Dispose() => computer.Close();
}
