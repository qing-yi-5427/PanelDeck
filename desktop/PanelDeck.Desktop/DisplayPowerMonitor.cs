using System.Runtime.InteropServices;

namespace PanelDeck;

// Windows reports console display power (display sleep, "turn off display") as a
// power-setting notification. It is the only signal the OS exposes for a display
// that went dark while the PC itself stayed awake.
//
// The recipient must be a top-level window, and WinForms only lets NativeWindow create
// system classes. A hidden Form is a top-level window whose class WinForms registers
// itself, so it cannot collide with later control class registrations.
internal sealed class DisplayPowerMonitor : Form
{
    internal static readonly Guid ConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");
    internal const int WmPowerBroadcast = 0x0218;
    internal const int PbtPowerSettingChange = 0x8013;
    // POWERBROADCAST_SETTING: GUID PowerSetting; DWORD DataLength; UCHAR Data[1].
    private const int DataOffset = 20;
    private IntPtr registration;
    // Wait for Windows' initial notification before allowing display-follow to wake the phone.
    internal bool DisplayOff { get; private set; } = true;
    internal bool Available => registration != IntPtr.Zero;
    internal event Action<bool>? Changed;

    internal DisplayPowerMonitor()
    {
        // Never shown: only the handle is needed as a power-notification recipient.
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Size = Size.Empty;
        try {
            _ = Handle;
            var setting = ConsoleDisplayState;
            registration = RegisterPowerSettingNotification(Handle, ref setting, 0);
            // Without the registration only display-follow is unavailable; power-state sync keeps working.
            if (registration == IntPtr.Zero) DiagnosticLog.Write("display-power", new InvalidOperationException("RegisterPowerSettingNotification returned null"));
        } catch (Exception ex) { DiagnosticLog.Write("display-power", ex); }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmPowerBroadcast && m.WParam.ToInt64() == PbtPowerSettingChange
            && TryReadDisplayState(m.LParam, out bool off)) {
            DisplayOff = off;
            // The controller invalidates its display state at suspend. Forward even
            // an unchanged OS report so this cache cannot swallow resume confirmation.
            // Transition deduplication and warm-up timing belong to that one state owner.
            Changed?.Invoke(off);
        }
        base.WndProc(ref m);
    }

    /// <summary>Reads POWERBROADCAST_SETTING for the console display GUID. 0 = off, 1 = on, 2 = dim.</summary>
    internal static bool TryReadDisplayState(IntPtr setting, out bool off)
    {
        off = false;
        if (setting == IntPtr.Zero) return false;
        if (Marshal.PtrToStructure<Guid>(setting) != ConsoleDisplayState) return false;
        uint length = unchecked((uint)Marshal.ReadInt32(setting, 16));
        if (length < 4) return false;
        int state = Marshal.ReadInt32(setting, DataOffset);
        // Dimming keeps the panel readable, so it counts as on.
        if (state < 0 || state > 2) return false;
        off = state == 0;
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && registration != IntPtr.Zero) {
            try { UnregisterPowerSettingNotification(registration); } catch (Exception ex) { DiagnosticLog.Write("display-power", ex); }
            registration = IntPtr.Zero;
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient, ref Guid setting, uint flags);
    [DllImport("user32.dll")]
    private static extern bool UnregisterPowerSettingNotification(IntPtr registration);
}
