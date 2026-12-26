using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

public enum SongShelf { All, Favourites, Recent, Packs }
public enum SongOrder { Title, Artist, Bpm, Length, Difficulty }

public sealed record SongGroup(int Id, string Key, int[] Charts);

// Stable chart IDs survive filtering, reordering and recycling of visible cards.
public sealed class SongIndex
{
    public IndexedChart[] Charts { get; }
    public SongGroup[] Groups { get; }
    public SongPack[] Packs { get; private set; } = [];
    public int Four { get; }
    public int Seven { get; }
    public int Nine { get; }
    public int Double => Charts.Length - Four - Seven - Nine;
    private readonly int[] groupByChart;
    private readonly LibraryFile?[] covers;
    private readonly SongSearch searchIndex;
    public SongGroup GroupOf(int chart) => Groups[groupByChart[chart]];
    public LibraryFile? CoverOf(int chart) => Charts[chart].Background ?? covers[groupByChart[chart]];

    public SongIndex(ScanResult scan, CancellationToken token = default, string rootName = "") : this(scan.Sets, token)
    {
        Packs = SongPacks.Build(scan, this, token, rootName);
    }

    public static SongIndex Combine(IReadOnlyList<ScanResult> scans, CancellationToken token = default)
    {
        var merged = new CombinedSongs(scans, token);
        var index = new SongIndex(merged.Sets(token), token);
        index.Packs = merged.Packs(index, token);
        return index;
    }

    public SongIndex(IEnumerable<BeatmapSet> sets, CancellationToken token = default)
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
            var ids = new int[charts.Count - start];
            for (int i = 0; i < ids.Length; i++) ids[i] = start + i;
            groups.Add(new(groups.Count, set.Key, ids));
        }
        Groups = groups.ToArray();
        Charts = charts.ToArray();
        groupByChart = new int[Charts.Length];
        covers = new LibraryFile?[Groups.Length];
        foreach (var group in Groups)
            foreach (var index in group.Charts)
            {
                groupByChart[index] = group.Id;
                if (Charts[index].Metadata.PlayKeys == 4) Four++;
                else if (Charts[index].Metadata.PlayKeys == 7) Seven++;
                else if (Charts[index].Metadata.PlayKeys == 9) Nine++;
                covers[group.Id] ??= Charts[index].Background;
            }
        searchIndex = new(this, token);
    }

    public SongPack[] QueryPacks(string search, int keys, PackKind kind, CancellationToken token = default) =>
        searchIndex.QueryPacks(search, keys, kind, token);

    public SongGroup[] Query(string search, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        CancellationToken token = default, int pack = -1) =>
        searchIndex.Query(search, keys, shelf, order, history, token, pack);

    public static double LengthMs(ChartMetadata m) =>
        m.PlayableLengthMs ?? m.EndTimeMs ?? Math.Max(0, m.Osu?.Stable?.TotalTimeMs ?? 0);

    public static double Level(ChartMetadata m)
    {
        if (m.Osu?.StarRating is > 0 and var stars) return stars;
        if (int.TryParse(m.PlayLevel, out int level)) return level;
        return m.Osu?.OverallDifficulty ?? 0;
    }

}
