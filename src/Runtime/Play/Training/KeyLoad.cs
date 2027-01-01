using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public readonly record struct LaneLoad(int Kps, int Peak, int Count);

// One sliding window for all lanes. Update on every counted press, including
// presses between frames, so even a long frame cannot hide a peak.
public sealed class KeyLoad
{
    private readonly LaneLoad[] lanes = new LaneLoad[PlayChart.MaxLanes];
    private int oldest;
    public int Current { get; private set; }
    public int Peak { get; private set; }
    public int Left { get; private set; }
    public int Middle { get; private set; }
    public int Right { get; private set; }
    public ref readonly LaneLoad Lane(int index) => ref lanes[index];

    internal void Reset()
    {
        oldest = Current = Peak = Left = Middle = Right = 0;
        Array.Clear(lanes);
    }

    internal void Expire(KeyEdge[] edges, int total, double now, bool inserting = false)
    {
        while (oldest < total)
        {
            ref readonly var old = ref edges[oldest & (edges.Length - 1)];
            if ((!inserting || total - oldest < edges.Length) && now - old.TimeMs < 1000) break;
            oldest++;
            if (!old.Counted) continue;
            ref var value = ref lanes[old.Lane];
            value = value with { Kps = value.Kps - 1 };
            Current--;
        }
    }

    internal void Press(int lane)
    {
        ref var value = ref lanes[lane];
        int next = value.Kps + 1;
        value = new(next, Math.Max(value.Peak, next), value.Count + 1);
        Peak = Math.Max(Peak, ++Current);
    }

    internal void Publish(KeyLoad source, int keys)
    {
        Current = source.Current;
        Peak = source.Peak;
        int left = 0, right = 0;
        for (int i = 0; i < keys; ++i)
        {
            lanes[i] = source.lanes[i];
            if (i < keys / 2) left += lanes[i].Kps;
            else if (i >= (keys + 1) / 2) right += lanes[i].Kps;
        }
        Left = left;
        Right = right;
        Middle = Current - left - right;
    }
}
