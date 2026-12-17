using System.Runtime.InteropServices;
using HidSharp;

namespace PanelDeck;

internal sealed record PeripheralReading(int? KeyboardBattery = null, int? MouseBattery = null);

// A hidden window on the interactive desktop, never loaded by the system collector.
internal sealed class PeripheralMonitor : Form
{
    private const int Input = 0xff, DeviceChange = 0xfe;
    private const uint InputSink = 0x100, DeviceNotify = 0x2000, Remove = 1;
    private const uint HeaderOnly = 0x10000005, FullReport = 0x10000003, DeviceName = 0x20000007;
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<Header>();
    private static readonly uint MouseSize = (uint)Marshal.SizeOf<MouseReport>();
    private readonly PeripheralActivity keyboard = new(), mouse = new();
    private readonly Dictionary<nint, PeripheralSource?> devices = new();
    private readonly CancellationTokenSource stop = new();
    private bool registered;
    private volatile PeripheralReading current = new();
    internal PeripheralReading Current => current;

    internal PeripheralMonitor()
    {
        ShowInTaskbar = false;
        try {
            registered = Register(Handle, InputSink | DeviceNotify);
            if (!registered) DiagnosticLog.Write("peripheral-input", new System.ComponentModel.Win32Exception());
        } catch (Exception ex) { DiagnosticLog.Write("peripheral-input", ex); }
    }

    private static bool Register(nint hwnd, uint flags) =>
        RegisterRawInputDevices([new(1, 6, flags, hwnd), new(1, 2, flags, hwnd)], 2, (uint)Marshal.SizeOf<Registration>());

    protected override void WndProc(ref Message m)
    {
        if (registered) {
            if (m.Msg == Input) Activity(m.LParam);
            else if (m.Msg == DeviceChange && devices.Remove(m.LParam, out var source) && source.HasValue) {
                if (keyboard.Active == source) { keyboard.Reset(); current = current with { KeyboardBattery = null }; }
                if (mouse.Active == source) { mouse.Reset(); current = current with { MouseBattery = null }; }
            }
        }
        base.WndProc(ref m);
    }

    private void Activity(nint input)
    {
        // Read only the header for keyboards. No key codes, hooks, or polling.
        uint length = HeaderSize;
        if (GetHeader(input, HeaderOnly, out var header, ref length, HeaderSize) != HeaderSize ||
            header.Device == 0 || header.Type > 1) return;
        bool isKeyboard = header.Type == 1;
        if (!devices.TryGetValue(header.Device, out var source)) {
            var name = new char[512];
            uint size = (uint)name.Length;
            uint n = GetRawInputDeviceInfoW(header.Device, DeviceName, name, ref size);
            if (n == 0 || n > name.Length) return;
            source = PeripheralActivity.Identify(isKeyboard, new string(name, 0, (int)n));
            devices[header.Device] = source;
        }
        if (!source.HasValue) return;
        if (!isKeyboard) {
            length = MouseSize;
            if (GetMouse(input, FullReport, out var report, ref length, HeaderSize) != MouseSize ||
                report.Header.Type != 0 || !PeripheralActivity.Moved(report.Flags, report.X, report.Y)) return;
        }
        long now = PeripheralProtocol.Now;
        uint age = unchecked((uint)now - GetMessageTime());
        if (age >= 4_000) return; // stale WM_INPUT queued before a long pause
        now -= age;
        var activity = isKeyboard ? keyboard : mouse;
        bool changed = activity.Active != source;
        if (!activity.Resume(source.Value, now)) return;
        if (changed) Publish(isKeyboard, null);
        if (source != PeripheralSource.HyzenUsb) RefreshBattery(activity, source.Value, now);
    }

    private void Publish(bool isKeyboard, int? value) =>
        current = isKeyboard ? current with { KeyboardBattery = value } : current with { MouseBattery = value };

    private async void RefreshBattery(PeripheralActivity activity, PeripheralSource source, long now)
    {
        int generation = activity.Generation;
        var token = stop.Token;
        int? value = null;
        try {
            value = await Task.Run(() => ReadBattery(source, now, token), token);
        } catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        catch (Exception ex) { DiagnosticLog.Write("peripheral-read", ex); }
        if (!token.IsCancellationRequested && generation == activity.Generation) Publish(activity == keyboard, value);
    }

    private static int? ReadBattery(PeripheralSource source, long now, CancellationToken token)
    {
        if (source == PeripheralSource.HyzenUsb) return null;
        using var stream = Open(source);
        if (stream == null) return null;
        stream.WriteTimeout = 800;
        return PeripheralProtocol.Read(stream, source, new byte[stream.Device.GetMaxInputReportLength()],
            stream.Device.GetMaxOutputReportLength(), now, token);
    }

    private static HidStream? Open(PeripheralSource source)
    {
        bool keyboard = source == PeripheralSource.HyzenReceiver;
        int vendor = keyboard ? 0x388d : 0x373b;
        int product = keyboard ? 0x0025 : source == PeripheralSource.AtkReceiver ? 0x11d9 : 0x11b6;
        uint usage = keyboard ? 0xff1c0092u : 0xff020002u;
        int id = keyboard ? 4 : 8;
        int size = keyboard ? 32 : 17;
        HidDevice? selected = null;
        foreach (var device in DeviceList.Local.GetHidDevices(vendor, product)) {
            if (device.GetMaxOutputReportLength() < size || device.GetMaxInputReportLength() < size) continue;
            var descriptor = device.GetReportDescriptor();
            if (!descriptor.DeviceItems.Any(item => item.Usages.GetAllValues().Contains(usage)) ||
                !descriptor.InputReports.Any(r => r.ReportID == id) ||
                !descriptor.OutputReports.Any(r => r.ReportID == id)) continue;
            if (selected != null) return null; // ambiguous receiver
            selected = device;
        }
        return selected != null && selected.TryOpen(out HidStream stream) ? stream : null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !stop.IsCancellationRequested) {
            stop.Cancel();
            if (registered) Register(0, Remove);
            registered = false;
            stop.Dispose();
        }
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Registration(ushort Page, ushort Usage, uint Flags, nint Window);
    [StructLayout(LayoutKind.Sequential)]
    private struct Header { internal uint Type, Size; internal nint Device, Parameter; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseReport
    {
        internal Header Header;
        internal ushort Flags;
        internal uint Buttons, RawButtons;
        internal int X, Y;
        internal uint Extra;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(Registration[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetMessageTime();
    [DllImport("user32.dll", EntryPoint = "GetRawInputData")]
    private static extern uint GetHeader(nint input, uint command, out Header data, ref uint size, uint headerSize);
    [DllImport("user32.dll", EntryPoint = "GetRawInputData")]
    private static extern uint GetMouse(nint input, uint command, out MouseReport data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetRawInputDeviceInfoW(nint device, uint command, [Out] char[] name, ref uint size);
}
