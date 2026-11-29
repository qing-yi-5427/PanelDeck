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
            SendMessage(monitor.Handle, DisplayPowerMonitor.WmPowerBroadcast, (IntPtr)DisplayPowerMonitor.PbtPowerSettingChange, buffer);
            check(changes == 3, "Duplicate valid reports reach the single controller state owner");

            long now = 0;
            var state = new DisplayFollowState(() => now);
            state.Attach(true, false);
            monitor.Changed += state.ReportDisplay;
            state.ReportPower(true);
            state.ReportPower(false);
            check(state.Read(ScreenFollowModes.Display, 1).Decide(false).Mode == "off", "Resume waits for a display report even if the monitor cached on");
            SendMessage(monitor.Handle, DisplayPowerMonitor.WmPowerBroadcast, (IntPtr)DisplayPowerMonitor.PbtPowerSettingChange, buffer);
            check(state.Read(ScreenFollowModes.Display, 1).Warming, "A duplicate OS on report confirms the post-suspend display state");
            now = 500;
            Marshal.WriteInt32(buffer, 20, 2);
            SendMessage(monitor.Handle, DisplayPowerMonitor.WmPowerBroadcast, (IntPtr)DisplayPowerMonitor.PbtPowerSettingChange, buffer);
            now = 1000;
            check(state.Read(ScreenFollowModes.Display, 1).Decide(false).Mode == "on", "Dim counts as on without restarting an active warm-up");
        } finally { Marshal.FreeHGlobal(buffer); }
        check(true, "Synthetic display power messages are handled and the monitor is disposed");
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
