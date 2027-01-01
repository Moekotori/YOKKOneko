namespace YokkoNeko.Runtime.Play;

public readonly record struct KeyEdge(double TimeMs, int Lane, bool Down, bool Counted);

// Writer and published frame own separate rings. Keep edges in playback ms,
// excluding pauses and replay transport speed. A resume can change the held
// mask, but never earns an extra click. Raw repeats are ignored here, too.
public sealed class PlayKeyHistory
{
    private const int Capacity = 512;
    private readonly KeyEdge[] edges = new KeyEdge[Capacity];
    private int total, down;
    private double chartOrigin, origin, rate = 1;
    public double NowMs { get; private set; }
    public int DownMask => down;
    public int Total => total;
    public KeyLoad Load { get; } = new();
    public int Count => Math.Min(Capacity, total);
    public ref readonly KeyEdge Recent(int index) => ref edges[(total - 1 - index) & (Capacity - 1)];

    internal void Reset(double initialRate)
    {
        total = down = 0;
        Load.Reset();
        chartOrigin = origin = NowMs = 0;
        rate = initialRate;
    }

    internal double Time(double chartMs) => origin + (chartMs - chartOrigin) / rate;

    internal void ChangeRate(double chartMs, double next)
    {
        if (next == rate) return;
        origin = Time(chartMs);
        chartOrigin = chartMs;
        rate = next;
    }

    internal bool Record(double chartMs, int lane, bool pressed, bool regrip = false)
    {
        int bit = 1 << lane;
        if (((down & bit) != 0) == pressed) return false;
        down ^= bit;
        double now = Time(chartMs);
        Load.Expire(edges, total, now, inserting: true);
        if (pressed && !regrip) Load.Press(lane);
        edges[total++ & (Capacity - 1)] = new(now, lane, pressed, pressed && !regrip);
        return true;
    }

    internal void Resume(double chartMs, int mask, int keys)
    {
        for (int lane = 0; lane < keys; lane++)
            Record(chartMs, lane, (mask & (1 << lane)) != 0, true);
    }

    internal void Publish(PlayKeyHistory source, double at, int keys)
    {
        NowMs = double.IsFinite(at) ? source.Time(at) : 0;
        source.Load.Expire(source.edges, source.total, NowMs);
        Load.Publish(source.Load, keys);
        if (total == source.total) return;
        down = source.down;
        int first = Math.Max(total > source.total ? 0 : total, source.total - Capacity);
        for (int i = first; i < source.total; i++)
            edges[i & (Capacity - 1)] = source.edges[i & (Capacity - 1)];
        total = source.total;
    }

    public int ClicksPerSecond() => Load.Current;
}
