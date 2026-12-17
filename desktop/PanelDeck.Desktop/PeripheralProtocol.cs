namespace PanelDeck;

internal enum PeripheralSource { HyzenReceiver, HyzenUsb, AtkReceiver, AtkUsb }

// Separate clocks for keyboard input and mouse motion. All state lives on the UI thread.
internal sealed class PeripheralActivity
{
    private long last;
    internal PeripheralSource? Active { get; private set; }
    internal int Generation { get; private set; }

    internal bool Resume(PeripheralSource source, long now)
    {
        bool resumed = Active != source || now - last >= 60_000;
        Active = source;
        last = now;
        if (resumed) Generation++;
        return resumed;
    }

    internal void Reset()
    {
        Active = null;
        Generation++;
    }

    internal static bool Moved(ushort flags, int x, int y) => (flags & 1) == 0 && (x != 0 || y != 0);

    internal static PeripheralSource? Identify(bool keyboard, string path)
    {
        var id = path.Split('#').ElementAtOrDefault(1)?.Split('&');
        if (id is not { Length: >= 2 }) return null;
        return (keyboard, id[0].ToUpperInvariant(), id[1].ToUpperInvariant()) switch {
            (true, "VID_388D", "PID_0025") => PeripheralSource.HyzenReceiver,
            (true, "VID_388D", "PID_0024") => PeripheralSource.HyzenUsb,
            (false, "VID_373B", "PID_11D9") => PeripheralSource.AtkReceiver,
            (false, "VID_373B", "PID_11B6") => PeripheralSource.AtkUsb,
            _ => null
        };
    }
}

// Only the online and battery queries are supported. No configuration or profile reads.
internal static class PeripheralProtocol
{
    private const byte HyzenOnline = 0xaa, HyzenBattery = 0x1a, AtkOnline = 3, AtkBattery = 4;
    // Match WM_INPUT timestamps. Unlike .NET 10's TickCount64, this includes
    // suspend time, so a pending query cannot wake a device after a long sleep.
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern long GetTickCount64();
    internal static long Now => OperatingSystem.IsWindows() ? GetTickCount64() : Environment.TickCount64;

    internal static int? Read(Stream stream, PeripheralSource source, byte[] buffer, int outputLength, long started, CancellationToken stop)
    {
        if (source == PeripheralSource.HyzenUsb) return null; // no battery on the wired endpoint
        bool keyboard = source == PeripheralSource.HyzenReceiver;
        // Hyzen Studio listens for the same input and usually queries at +300 ms.
        // Share its answer if possible. Never start another transaction on a busy channel.
        bool busy = false;
        long deadline = started + 400;
        while (Receive(stream, buffer, deadline) is { } report) {
            stop.ThrowIfCancellationRequested();
            busy = true;
            if (keyboard ? HyzenReply(report.Span, HyzenBattery) : AtkReply(report.Span, AtkBattery))
                return Percent(report.Span[keyboard ? 8 : 6]);
            deadline = started + 4_000;
        }
        if (busy || Now - started >= 4_000) return null;
        stop.ThrowIfCancellationRequested();
        if (keyboard) {
            // Windows expects the descriptor's full output length, including padding.
            var frame = new byte[outputLength];
            if (QueryHyzen(stream, buffer, frame, HyzenOnline) is not > 0) return null;
            stop.ThrowIfCancellationRequested();
            return Percent(QueryHyzen(stream, buffer, frame, HyzenBattery));
        }
        if (source == PeripheralSource.AtkReceiver && QueryAtk(stream, buffer, AtkOnline) != 1) return null;
        stop.ThrowIfCancellationRequested();
        return Percent(QueryAtk(stream, buffer, AtkBattery));
    }

    private static int? Percent(byte? value) => value <= 100 ? value : null;

    private static ReadOnlyMemory<byte>? Receive(Stream stream, byte[] buffer, long deadline)
    {
        long remaining = deadline - Now;
        if (remaining <= 0) return null;
        stream.ReadTimeout = (int)remaining;
        try {
            int length = stream.Read(buffer, 0, buffer.Length);
            if (length == 0) throw new EndOfStreamException();
            return buffer.AsMemory(0, length);
        } catch (TimeoutException) { return null; }
    }

    // A receiver can report a zero payload length while still supplying byte 8.
    private static bool HyzenReply(ReadOnlySpan<byte> report, byte command) =>
        report.Length >= 9 && report[0] == 4 && report[3] == command && report[5] == 0 && report[6] == 0;

    private static byte? QueryHyzen(Stream stream, byte[] buffer, byte[] frame, byte command)
    {
        frame[0] = 4;
        bool Exchange(byte code, long deadline)
        {
            frame[3] = code;
            stream.Write(frame, 0, frame.Length);
            while (Receive(stream, buffer, deadline) is { } report) {
                if (code is 1 or 2 ? report.Length >= 4 && buffer[0] == 4 && buffer[3] == code
                                   : HyzenReply(report.Span, code)) return true;
            }
            return false;
        }
        long end = Now + 3_000;
        if (!Exchange(1, end)) return null;
        byte? value;
        bool closed;
        try { value = Exchange(command, end) ? buffer[8] : null; }
        finally { closed = Exchange(2, Now + 1_000); }
        return closed ? value : null;
    }

    private static byte Checksum(ReadOnlySpan<byte> frame)
    {
        int sum = 0x55;
        foreach (byte b in frame[..16]) sum -= b;
        return unchecked((byte)sum);
    }

    private static bool AtkReply(ReadOnlySpan<byte> report, byte command) =>
        report.Length >= 17 && report[0] == 8 && report[1] == command && report[2] == 0 &&
        report[5] >= (command == AtkBattery ? 2 : 1) && report[5] <= 10 && report[16] == Checksum(report);

    private static byte? QueryAtk(Stream stream, byte[] buffer, byte command)
    {
        var frame = new byte[17];
        frame[0] = 8;
        frame[1] = command;
        frame[16] = Checksum(frame);
        stream.Write(frame, 0, frame.Length);
        long end = Now + 800;
        while (Receive(stream, buffer, end) is { } report)
            if (AtkReply(report.Span, command)) return buffer[6];
        return null;
    }
}
