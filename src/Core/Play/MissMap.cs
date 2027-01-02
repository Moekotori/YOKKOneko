namespace YokkoNeko.Core.Play;

// Bound the amount of work and memory even if a dense chart goes completely unplayed.
// The target time identifies what to review. The scoring clock is unchanged.
public sealed class MissMap(int endMs)
{
    private struct Bucket { public int First, Last, Count; }
    private readonly Bucket[] bins = new Bucket[1024];
    private readonly int step = Math.Max(1, (endMs + 1023) / 1024);

    // A compact, value-type snapshot for the live song overview.
    public UInt128 Markers { get; private set; }

    internal void Add(int target)
    {
        target = Math.Clamp(target, 0, Math.Max(0, endMs));
        ref var bin = ref bins[Math.Min(bins.Length - 1, target / step)];
        if (bin.Count == 0 || target < bin.First) bin.First = target;
        if (bin.Count == 0 || target > bin.Last) bin.Last = target;
        ++bin.Count;
        Markers |= UInt128.One << (int)Math.Min(127, target * 128L / Math.Max(1, endMs));
    }

    // Only materialise sections once the session has stopped. An extended run
    // of misses is split into short, independently repeatable phrases.
    public readonly record struct Section(int FirstMs, int LastMs, int Count);
    public Section[] Sections()
    {
        var results = new List<Section>();
        foreach (ref readonly var bin in bins.AsSpan())
        {
            if (bin.Count == 0) continue;
            if (results.Count > 0 && results[^1] is var last &&
                bin.First - last.LastMs <= 1500 && bin.Last - last.FirstMs <= 6000)
                results[^1] = new(last.FirstMs, bin.Last, last.Count + bin.Count);
            else results.Add(new(bin.First, bin.Last, bin.Count));
        }
        return results.ToArray();
    }
}
