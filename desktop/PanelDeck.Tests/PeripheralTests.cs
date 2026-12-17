using PanelDeck;
using static PanelDeck.PeripheralSource;

internal static class PeripheralTests
{
    internal static void Run(Action<bool, string> check)
    {
        var keyboard = new PeripheralActivity();
        var mouse = new PeripheralActivity();
        check(PeripheralActivity.Identify(true, @"\\?\HID#vid_388d&pid_0025&MI_00#123") == HyzenReceiver &&
              PeripheralActivity.Identify(false, @"\\?\HID#VID_373B&PID_11D9&Col02#123") == AtkReceiver &&
              PeripheralActivity.Identify(false, @"\\?\HID#VID_373B&PID_11B6#123") == AtkUsb, "Recognizes the keyboard and both mouse connections");
        check(PeripheralActivity.Identify(false, "HID#VID_388D&PID_0025") == null &&
              PeripheralActivity.Identify(true, "HID#VID_373B&PID_11D9") == null &&
              PeripheralActivity.Identify(true, "HID#VID_388D&PID_00250") == null, "Ignores cross-device collections and unknown product IDs");
        check(!PeripheralActivity.Moved(0, 0, 0) && !PeripheralActivity.Moved(1, 2, 1) &&
              PeripheralActivity.Moved(0, -1, 0) && PeripheralActivity.Moved(0, 0, 5), "Only relative mouse motion counts");
        check(keyboard.Resume(HyzenReceiver, 0) && mouse.Resume(AtkReceiver, 1) &&
              !keyboard.Resume(HyzenReceiver, 59_999) && !keyboard.Resume(HyzenReceiver, 60_003) &&
              mouse.Resume(AtkReceiver, 60_001) && keyboard.Resume(HyzenReceiver, 120_003), "Idle periods are independent and measured from the latest input");
        check(keyboard.Resume(HyzenUsb, 120_004), "Switching to wired invalidates receiver readings");
        int generation = keyboard.Generation;
        keyboard.Reset();
        check(generation != keyboard.Generation && keyboard.Resume(HyzenUsb, 120_005), "Disconnect invalidates in-flight results and rearms input");

        var wired = new Reports();
        check(wired.Sample(HyzenUsb) == null && wired.Sent.Count == 0, "Wired keyboard never wakes the receiver");
        var stale = new Reports();
        check(stale.Sample(HyzenReceiver, 5_000) == null && stale.Sent.Count == 0, "Stale input cannot wake a keyboard after suspend");
        var shared = new Reports(Hyzen(1), Hyzen(0x1a, 70));
        check(shared.Sample(HyzenReceiver) == 70 && shared.Sent.Count == 0, "Reuse driver battery replies without duplicate commands");
        var busy = new Reports(Hyzen(1));
        check(busy.Sample(HyzenReceiver) == null && busy.Sent.Count == 0, "No new transfer over an existing transaction");
        var receiver = new Reports(null, Hyzen(1), Hyzen(0xaa, 255), Hyzen(2), Hyzen(1), Hyzen(0x1a, 0), Hyzen(2));
        check(receiver.Sample(HyzenReceiver) == 0 && receiver.Sent.SequenceEqual(new byte[] {1, 0xaa, 2, 1, 0x1a, 2}), "HYZEN accepts zero percent even with zero payload length");
        var offline = new Reports(null, Hyzen(1), Hyzen(0xaa, 0), Hyzen(2));
        check(offline.Sample(HyzenReceiver) == null && offline.Sent.Count == 3, "Offline keyboard skips battery request");
        var truncated = new Reports(null, Hyzen(1), Hyzen(0xaa)[..8], null, Hyzen(2));
        check(truncated.Sample(HyzenReceiver) == null && truncated.Sent.Last() == 2, "Missing payload still closes the session");
        var bad = Atk(4, 17);
        bad[16]++;
        check(new Reports(bad).Sample(AtkReceiver) == null && new Reports(Atk(4, 101)).Sample(AtkReceiver) == null, "ATK checksum and percentage are validated");
        var wireless = new Reports(null, Atk(3, 1), Atk(4, 100));
        check(wireless.Sample(AtkReceiver) == 100 && wireless.Sent.SequenceEqual(new byte[] {3, 4}), "Wireless mouse checks online state first");
        var usb = new Reports(null, Atk(4, 0));
        check(usb.Sample(AtkUsb) == 0 && usb.Sent.SequenceEqual(new byte[] {4}), "USB mouse accepts zero without querying receiver");
    }

    private static byte[] Hyzen(byte command, byte value = 0) => [4, 0, 0, command, 0, 0, 0, 0, value];
    private static byte[] Atk(byte command, byte value)
    {
        byte[] report = [8, command, 0, 0, 0, 2, value, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        report[16] = unchecked((byte)(0x55 - 8 - command - 2 - value));
        return report;
    }

    private sealed class Reports(params byte[]?[] replies) : MemoryStream
    {
        private readonly Queue<byte[]?> queue = new(replies);
        internal readonly List<byte> Sent = new();
        internal int? Sample(PeripheralSource source, long age = 0) => PeripheralProtocol.Read(this, source, new byte[64],
            source == HyzenReceiver ? 64 : 17, PeripheralProtocol.Now - age, default);
        public override int ReadTimeout { get; set; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (!queue.TryDequeue(out var reply) || reply == null) throw new TimeoutException();
            reply.CopyTo(buffer, offset);
            return reply.Length;
        }
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (buffer[0] == 8 && count == 17 && buffer[16] == 0x55 - 8 - buffer[1]) Sent.Add(buffer[1]);
            else if (buffer[0] == 4 && count >= 32) Sent.Add(buffer[3]);
            else throw new Exception("Invalid battery command");
        }
    }
}
