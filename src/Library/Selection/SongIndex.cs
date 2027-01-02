using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

public enum SongShelf { All, Favourites, Recent, Packs }

public sealed record SongGroup(int Id, string Key, int[] Charts);

// Stable chart IDs survive filtering, reordering and recycling of visible cards.
public sealed class SongIndex
{
    public IndexedChart[] Charts { get; }
    public SongGroup[] Groups { get; }
    public SongPack[] Packs { get; private set; } = [];
    private readonly KeyCounts counts;
    public int Four => counts.Four;
    public int Five => counts.Five;
    public int Six => counts.Six;
    public int Seven => counts.Seven;
    public int Eight => counts.Eight;
    public int Nine => counts.Nine;
    public int Ten => counts.Ten;
    public int Double => counts.Double;
    private readonly int[] groupByChart;
    private readonly LibraryFile?[] covers;
    private readonly SongGroup?[] singles;
    internal SongSearch Search { get; }
    internal SongGrouping Grouping { get; }
    internal SongVisuals Visuals { get; }
    public Dans.DanDirectoryCache Courses { get; } = new();
    public SongGroup GroupOf(int chart) => Groups[groupByChart[chart]];
    internal SongGroup Single(int id)
    {
        ref var single = ref singles[id];
        if (Volatile.Read(ref single) is { } cached) return cached;
        var group = GroupOf(id);
        if (group.Charts.Length == 1) return group;
        var row = group with { Charts = [id] };
        return Interlocked.CompareExchange(ref single, row, null) ?? row;
    }
    public LibraryFile? CoverOf(int chart) => Charts[chart].Background ?? covers[groupByChart[chart]];

    public SongIndex(ScanResult scan, CancellationToken token = default, string rootName = "")
        : this(scan, token, rootName, null) { }

    internal SongIndex(ScanResult scan, CancellationToken token, string rootName, SongIndex? previous)
        : this(scan, CombinedSongs.IfDuplicates(scan, token), token, rootName, previous) { }

    private SongIndex(ScanResult scan, CombinedSongs? merged, CancellationToken token, string rootName, SongIndex? previous)
        : this(merged?.Sets(token) ?? scan.Sets, token, previous)
    {
        Packs = merged?.Packs(this, token, rootName) ?? SongPacks.Build(scan, this, token, rootName);
    }

    public static SongIndex Combine(IReadOnlyList<ScanResult> scans, CancellationToken token = default) =>
        Combine(scans, token, null);

    internal static SongIndex Combine(IReadOnlyList<ScanResult> scans, CancellationToken token, SongIndex? previous)
    {
        var merged = new CombinedSongs(scans, token);
        var index = new SongIndex(merged.Sets(token), token, previous);
        index.Packs = merged.Packs(index, token);
        return index;
    }

    public SongIndex(IEnumerable<BeatmapSet> sets, CancellationToken token = default)
        : this(sets, token, null) { }

    private SongIndex(IEnumerable<BeatmapSet> sets, CancellationToken token, SongIndex? previous)
    {
        List<IndexedChart> charts = [];
        List<SongGroup> groups = [];
        foreach (var set in sets)
        {
            token.ThrowIfCancellationRequested();
            int start = charts.Count;
            foreach (var chart in set.Difficulties)
                if (PlayFiles.Supported(chart)) charts.Add(chart);
            if (charts.Count == start) continue;
            if (previous != null && groups.Count < previous.Groups.Length &&
                previous.Groups[groups.Count] is var old && old.Key == set.Key &&
                old.Charts.Length == charts.Count - start && old.Charts[0] == start)
            {
                groups.Add(old);
                continue;
            }
            var ids = new int[charts.Count - start];
            for (int i = 0; i < ids.Length; i++) ids[i] = start + i;
            groups.Add(new(groups.Count, set.Key, ids));
        }
        Groups = groups.ToArray();
        Charts = charts.ToArray();
        BmsSampleBank.Link(Charts, token);
        Visuals = new(Charts);
        groupByChart = new int[Charts.Length];
        covers = new LibraryFile?[Groups.Length];
        foreach (var group in Groups)
            foreach (var index in group.Charts)
            {
                groupByChart[index] = group.Id;
                counts.Add(Charts[index].Metadata);
                covers[group.Id] ??= Charts[index].Background;
            }
        Grouping = new(this);
        singles = new SongGroup[Charts.Length];
        Search = new(this, token, previous?.Search);
    }

    public SongPack[] QueryPacks(string search, int keys, PackKind kind, CancellationToken token = default,
        SongPack[]? custom = null, SongHistory? history = null) =>
        Search.QueryPacks(SongTerm.Split(search, patternKeywords: false), keys, kind, token, custom, history);

    public SongGroup[] Query(string search, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        CancellationToken token = default, int pack = -1, SongGroup[]? scope = null) =>
        Search.Query(SongTerm.Split(search, patternKeywords: false), keys, shelf, order, history, token, pack, scope);

    public static double LengthMs(ChartMetadata m) =>
        m.PlayableLengthMs ?? m.EndTimeMs ?? Math.Max(0, m.Osu?.Stable?.TotalTimeMs ?? 0);

    public static string RankedStatus(ChartMetadata m) => SongGrouping.Status(m);

    public static double Level(ChartMetadata m)
    {
        if (m.Osu?.StarRating is > 0 and var stars) return stars;
        if (int.TryParse(m.PlayLevel, out int level)) return level;
        return m.Osu?.OverallDifficulty ?? 0;
    }

}
