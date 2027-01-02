namespace YokkoNeko.Library.Index;

// A single cumulative update refers directly to the last full file. Never chain
// updates or keep previous search indexes alive. Compact after large edits.
internal sealed class IndexBasis(byte[] digest, IReadOnlyList<IndexedChart> charts, IReadOnlyList<BeatmapSet> sets)
{
    public byte[] Digest => digest;
    public IReadOnlyList<IndexedChart> Charts => charts;
    public IReadOnlyList<BeatmapSet> Sets => sets;

    // Local folder deltas keep untouched sets by reference. Retain only the
    // lookup for the full snapshot, even after many successive imports.
    private readonly Lazy<Dictionary<BeatmapSet, int>> positions = new(() =>
    {
        var ids = new Dictionary<BeatmapSet, int>(sets.Count, ReferenceEqualityComparer.Instance);
        for (int i = 0; i < sets.Count; i++) ids.Add(sets[i], i + 1);
        return ids;
    });

    public static IndexBasis? Create(ReadOnlySpan<byte> hash, ScanResult scan) =>
        scan.LazerDatabase == null && scan.Charts.Count >= 512 ? new(hash.ToArray(), scan.Charts, scan.Sets) : null;

    public sealed record Links(int[] Rows, IReadOnlyDictionary<BeatmapSet, int> Sets);

    public Links? References(ScanResult scan, CancellationToken token)
    {
        int limit = Math.Min(512, charts.Count / 8);
        if (scan.LazerDatabase != null || Math.Abs(scan.Charts.Count - charts.Count) > limit) return null;
        // Both lists use ScanOrder. Zero denotes a new payload, other values
        // are strictly increasing, one-based positions in the full snapshot.
        var references = new int[scan.Charts.Count];
        int cursor = 0, reused = 0;
        for (int i = 0; i < references.Length; i++)
        {
            if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
            var chart = scan.Charts[i];
            while (cursor < charts.Count && !ReferenceEquals(chart, charts[cursor]))
            {
                int cmp = ScanOrder.CompareFile(charts[cursor].File, chart.File);
                if (cmp > 0 || cmp == 0 && charts[cursor].Metadata.DifficultyIndex > chart.Metadata.DifficultyIndex)
                    break;
                cursor++;
            }
            if (cursor < charts.Count && ReferenceEquals(chart, charts[cursor]))
            {
                references[i] = ++cursor;
                reused++;
            }
            if (i + 1 - reused > limit || cursor - reused > limit) return null;
        }
        return charts.Count - reused <= limit ? new(references, positions.Value) : null;
    }
}
