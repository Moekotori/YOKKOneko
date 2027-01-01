using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Input;

// A composite keyboard can expose several handles. Keep only sources that
// currently hold a bound key and never let another handle release that key.
internal sealed class RawKeySources(LaneInputQueue inputs)
{
    private readonly (nint Device, KeyboardHolds Held)[] sources = new (nint, KeyboardHolds)[16];
    private int count;

    private int Find(nint device)
    {
        int i = 0;
        while (i < count && sources[i].Device != device) i++;
        return i;
    }

    public void Capture(nint device, long timestamp, int slot, bool down)
    {
        int index = Find(device);
        if (index == count)
        {
            if (!down) return;
            if (count == sources.Length) { inputs.Invalidate(); return; }
            sources[count++] = (device, default);
        }

        if (!sources[index].Held.Change(slot, down, out int lane)) return;
        if (!down)
        {
            if (sources[index].Held.Empty) sources[index] = sources[--count];
            for (int i = 0; i < count; i++)
                if (sources[i].Held.Down(lane)) return;
        }
        // The queue deduplicates overlapping downs. No time gate on a re-press.
        inputs.Capture(timestamp, lane, down);
    }

    public void Removed(nint device)
    {
        if (Find(device) < count) inputs.Invalidate();
    }
}
