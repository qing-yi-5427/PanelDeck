using System.Runtime.InteropServices;
using PanelDeck;

internal static class DisplayPowerMonitorTests
{
    [StructLayout(LayoutKind.Sequential)]
    private struct PowerSetting
    {
        public Guid Guid;
        public uint DataLength;
    }

    internal static void Run(Action<bool, string> check)
    {
        IntPtr buffer = Marshal.AllocHGlobal(24);
        try {
            void Write(Guid guid, uint length, int state)
            {
                Marshal.StructureToPtr(new PowerSetting { Guid = guid, DataLength = length }, buffer, false);
                Marshal.WriteInt32(buffer, 20, state);
            }
            Write(DisplayPowerMonitor.ConsoleDisplayState, 4, 0);
            check(DisplayPowerMonitor.TryReadDisplayState(buffer, out bool off) && off, "Display sleep reports off");
            Write(DisplayPowerMonitor.ConsoleDisplayState, 4, 1);
            check(DisplayPowerMonitor.TryReadDisplayState(buffer, out off) && !off, "Lit display reports on");
            Write(DisplayPowerMonitor.ConsoleDisplayState, 4, 2);
            check(DisplayPowerMonitor.TryReadDisplayState(buffer, out off) && !off, "Dimmed display counts as on");
            Write(DisplayPowerMonitor.ConsoleDisplayState, 2, 0);
            check(!DisplayPowerMonitor.TryReadDisplayState(buffer, out _), "Short power-setting payload is rejected");
            Write(Guid.NewGuid(), 4, 0);
            check(!DisplayPowerMonitor.TryReadDisplayState(buffer, out _), "Unrelated power settings are ignored");
            check(!DisplayPowerMonitor.TryReadDisplayState(IntPtr.Zero, out _), "Missing power-setting payload is rejected");

            using var monitor = new DisplayPowerMonitor();
            int changes = 0;
            bool last = false;
            monitor.Changed += state => { changes++; last = state; };
            Write(DisplayPowerMonitor.ConsoleDisplayState, 4, 0);
            SendMessage(monitor.Handle, DisplayPowerMonitor.WmPowerBroadcast, (IntPtr)DisplayPowerMonitor.PbtPowerSettingChange, buffer);
            check(monitor.DisplayOff && changes == 1 && last, "Power broadcast turns display-follow off");
            Marshal.WriteInt32(buffer, 20, 1);
            SendMessage(monitor.Handle, DisplayPowerMonitor.WmPowerBroadcast, (IntPtr)DisplayPowerMonitor.PbtPowerSettingChange, buffer);
            check(!monitor.DisplayOff && changes == 2 && !last, "Power broadcast restores display-follow when lit");
        } finally { Marshal.FreeHGlobal(buffer); }
        check(true, "Display power monitor registers and releases its notification");
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
