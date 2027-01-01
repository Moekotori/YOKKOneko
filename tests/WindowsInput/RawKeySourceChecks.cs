using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Input;

internal static class RawKeySourceChecks
{
    public static void Run()
    {
        var queue = new LaneInputQueue();
        var keys = new RawKeySources(queue);
        void Expect(long stamp, int lane, bool down)
        {
            if (!queue.TryRead(stamp, out var edge) || edge != new LaneInput(stamp, lane, down))
                throw new InvalidOperationException($"Wrong edge at {stamp} on lane {lane}");
        }

        keys.Capture(1, 1, 0, true);
        keys.Capture(1, 2, 0, true);
        keys.Capture(2, 3, 0, false);
        keys.Capture(2, 4, 0, true);
        keys.Capture(2, 5, 15, true);
        keys.Capture(1, 6, 0, false);
        keys.Removed(1);
        keys.Removed(3);
        keys.Capture(2, 7, 0, false);
        keys.Capture(2, 7, 0, true);
        keys.Capture(2, 8, 0, false);
        keys.Capture(2, 9, 15, false);
        Expect(1, 0, true);
        Expect(5, 15, true);
        Expect(7, 0, false);
        Expect(7, 0, true);
        Expect(8, 0, false);
        Expect(9, 15, false);
        if (queue.HasPressedKeys || queue.Overflowed || queue.TryRead(long.MaxValue, out _))
            throw new InvalidOperationException("Unexpected multi-keyboard state");

        int[] row = [83, 68, 70, 32, 74, 75, 76];
        var slots = new int[PhysicalScanCodes.Count];
        if (RawLaneKeyboard.Map(row, slots, new(3, 86)) != 127) throw new Exception("7K bindings");
        int space = slots[PhysicalScanCodes.Binding(32)], alt = slots[PhysicalScanCodes.Binding(86)];
        keys.Capture(1, 10, space, true);
        keys.Capture(1, 11, alt, true);
        keys.Capture(1, 12, space, false);
        keys.Capture(1, 13, space, false);
        keys.Capture(2, 14, space, true);
        keys.Capture(1, 15, alt, false);
        keys.Capture(2, 16, space, false);
        keys.Capture(1, 16, alt, true);
        keys.Capture(1, 17, alt, false);
        Expect(10, 3, true);
        Expect(16, 3, false);
        Expect(16, 3, true);
        Expect(17, 3, false);
        if (RawLaneKeyboard.Map(row, slots, new(3, int.MaxValue)) != 119 ||
            slots[PhysicalScanCodes.Binding(32)] >= 0) throw new Exception("Partial raw binding on one lane");

        // Synthetic 8 kHz intervals in microseconds. Also exercise slot reuse and ring wrap.
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int n = 0; n < 1024; n++)
        {
            int device = n / 2, lane = device % 7;
            bool down = (n & 1) == 0;
            keys.Capture(device, n * 125, lane, down);
            Expect(n * 125, lane, down);
        }
        if (GC.GetAllocatedBytesForCurrentThread() != allocated || queue.Overflowed || queue.HasPressedKeys)
            throw new InvalidOperationException("Burst lost input or allocated memory");
        keys.Capture(0, 200000, 3, true);
        keys.Removed(0);
        if (!queue.Overflowed) throw new InvalidOperationException("Lost key-up on removal");

        queue = new();
        keys = new(queue);
        for (int i = 0; i < 17; i++) keys.Capture(i, i, 0, true);
        if (!queue.Overflowed) throw new InvalidOperationException("Silent source overflow");
    }
}
