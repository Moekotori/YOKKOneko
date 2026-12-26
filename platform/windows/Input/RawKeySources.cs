using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Input;

// A composite keyboard can expose several handles. Keep only sources that
// currently hold a bound key and never let another handle release that key.
internal sealed class RawKeySources(LaneInputQueue inputs)
{
    private readonly (nint Device, int Held)[] sources = new (nint, int)[16];
    private int count;

    private int Find(nint device)
    {
        int i = 0;
        while (i < count && sources[i].Device != device) i++;
        return i;
    }

    public void Capture(nint device, long timestamp, int lane, bool down)
    {
        int index = Find(device);
        if (index == count)
        {
            if (!down) return;
            if (count == sources.Length) { inputs.Invalidate(); return; }
            sources[count++] = (device, 0);
        }

        int bit = 1 << lane;
        if (((sources[index].Held & bit) != 0) == down) return;
        sources[index].Held ^= bit;
        if (!down)
        {
            if (sources[index].Held == 0) sources[index] = sources[--count];
            for (int i = 0; i < count; i++)
                if ((sources[i].Held & bit) != 0) return;
        }
        // The queue deduplicates overlapping downs. No time gate on a re-press.
        inputs.Capture(timestamp, lane, down);
    }

    public void Removed(nint device)
    {
        if (Find(device) < count) inputs.Invalidate();
    }
}
