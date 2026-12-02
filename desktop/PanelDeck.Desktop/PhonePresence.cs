using Microsoft.AspNetCore.Http;

namespace PanelDeck;

public sealed record PhoneReport(string Address, int Battery, bool Charging, bool Feedback,
    bool Interactive, bool PanelVisible, bool WakeAllowed, string? AcknowledgedMode, string? Version, int DisplayState)
{
    public static PhoneReport Read(string address, IQueryCollection query)
    {
        bool feedback = query["feedback"] == "1";
        string ack = query["ack"].ToString(), version = query["version"].ToString();
        int battery = int.TryParse(query["battery"], out var value) && value is >= 0 and <= 100 ? value : -1;
        int display = int.TryParse(query["display"], out var state) && state is >= 1 and <= 6 ? state : 0;
        return new(address, battery, query["charging"] == "1", feedback, query["interactive"] == "1",
            query["visible"] == "1", query["wake"] == "1", feedback && ack is ("on" or "off") ? ack : null,
            feedback && version.Length is > 0 and <= 20 && System.Version.TryParse(version, out _) ? version : null, display);
    }

}

internal sealed class PhonePresence
{
    private readonly Dictionary<string, (PhoneReport Report, long At)> peers = new();
    private readonly Dictionary<string, (ScreenDecision Decision, long At)> commands = new();
    private const int Expiry = 25000;
    internal void Update(PhoneReport report, long now)
    {
        lock (peers) {
            foreach (var key in peers.Keys.Where(key => now - peers[key].At >= Expiry).ToArray()) {
                peers.Remove(key);
                commands.Remove(key);
            }
            peers[report.Address] = (report, now);
        }
    }

    internal void Sent(string address, ScreenDecision decision, long now)
    {
        lock (peers) if (peers.ContainsKey(address)) commands[address] = (decision, now);
    }

    internal bool CanCapture(bool enabled, bool suspended, bool manualOff, bool displayOff, long now)
    {
        if (!enabled || suspended || manualOff || displayOff) return false;
        lock (peers) return peers.Values.Any(p => now - p.At < Expiry &&
            (!p.Report.Feedback || (p.Report.Interactive && p.Report.PanelVisible && p.Report.DisplayState is 0 or 2 or 5)));
    }

    internal string Describe(Snapshot snapshot, long now)
    {
        lock (peers) {
            if (peers.Count == 0) return "等待手机首次连接。";
            var lines = new List<string>();
            foreach (var (report, at) in peers.Values.OrderByDescending(p => p.At)) {
                var target = snapshot.Screen;
                var online = now - at < Expiry;
                string prefix = $"{report.Address} · {(report.Version == null ? "协议 2" : "Android " + report.Version)} · {(online ? "在线" : "离线")} · 上次心跳 {(now - at) / 1000} 秒前";
                string detail = report.Feedback
                    ? $"手机最近确认 {Mode(report.AcknowledgedMode)} · 系统显示{Display(report.DisplayState)} · {(report.Interactive ? "可交互" : "不可交互")} · 面板{(report.PanelVisible ? "可见" : "不可见")} · 自动亮屏权限{(report.WakeAllowed ? "已开" : "未开")}"
                    : "手机未上报屏幕能力，按电脑策略采集 FPS";
                string sent = commands.TryGetValue(report.Address, out var command)
                    ? $"{Mode(command.Decision.Mode)}（{(now - command.At) / 1000} 秒前）" : "尚无记录";
                lines.Add($"{prefix}\n当前策略 {Mode(target.Mode)} · {target.Reason}\n上次发送 {sent}\n{detail}");
            }
            return string.Join("\n\n", lines);
        }
    }
    private static string Mode(string? mode) => mode switch { "on" => "亮屏", "off" => "息屏", _ => "待确认" };
    private static string Display(int value) => value switch { 1 => "已关", 2 => "已开", 3 or 4 => "环境显示", 5 => "VR", 6 => "已暂停", _ => "未知" };
}
