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
    private readonly int[] groupByChart;
    private readonly LibraryFile?[] covers;
    public SongGroup GroupOf(int chart) => Groups[groupByChart[chart]];
    public LibraryFile? CoverOf(int chart) => Charts[chart].Background ?? covers[groupByChart[chart]];

    public SongIndex(ScanResult scan, CancellationToken token = default, string rootName = "") : this(scan.Sets, token)
    {
        Packs = SongPacks.Build(scan, this, token, rootName);
    }

    public static SongIndex Combine(IReadOnlyList<ScanResult> scans, CancellationToken token = default)
    {
        // A folder and its subdirectory can both be mounted. A physical difficulty appears once.
        var seen = new HashSet<(LibraryFile File, int Difficulty)>();
        var origins = new Dictionary<IndexedChart, int>(ReferenceEqualityComparer.Instance);
        var sets = new List<BeatmapSet>();
        for (int i = 0; i < scans.Count; i++)
            foreach (var set in scans[i].Sets)
            {
                token.ThrowIfCancellationRequested();
                var distinct = set.Difficulties.Where(c => PlayFiles.Supported(c) &&
                    seen.Add((c.File, c.Metadata.DifficultyIndex))).ToArray();
                if (distinct.Length == 0) continue;
                origins[distinct[0]] = i;
                sets.Add(set with { Difficulties = distinct });
            }
        var index = new SongIndex(sets.OrderBy(s => s.Metadata.Title, StringComparer.OrdinalIgnoreCase), token);
        var groups = index.Groups.ToLookup(g => origins[index.Charts[g.Charts[0]]]);
        var packs = new List<SongPack>();
        for (int i = 0; i < scans.Count; i++)
            foreach (var pack in SongPacks.Build(scans[i], index, token, "", groups[i]))
                packs.Add(pack with { Id = packs.Count });
        index.Packs = packs.ToArray();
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
            if (charts.Count > start)
                groups.Add(new(groups.Count, set.Key, Enumerable.Range(start, charts.Count - start).ToArray()));
        }
        Groups = groups.ToArray();
        Charts = charts.ToArray();
        groupByChart = new int[Charts.Length];
        covers = new LibraryFile?[Groups.Length];
        foreach (var group in Groups)
            foreach (var index in group.Charts)
            {
                groupByChart[index] = group.Id;
                covers[group.Id] ??= Charts[index].Background;
            }
    }

    public SongPack[] QueryPacks(string search, int keys, PackKind kind, CancellationToken token = default)
    {
        var words = SongTerm.Split(search);
        if (words.Length == 0 && keys == 0 && kind == PackKind.All) return Packs;
        List<SongPack> result = [];
        foreach (var pack in Packs)
        {
            token.ThrowIfCancellationRequested();
            if (kind != PackKind.All && kind != pack.Kind || keys == 4 && pack.Four == 0 || keys == 7 && pack.Seven == 0)
                continue;
            var terms = words.Length == 0 ? words : Array.FindAll(words,
                w => !w.Plain || !pack.Name.Contains(w.Text, StringComparison.OrdinalIgnoreCase));
            if (terms.Length == 0 && keys == 0) result.Add(pack);
            else
            {
                List<SongGroup> songs = [];
                foreach (var song in pack.Songs)
                {
                    token.ThrowIfCancellationRequested();
                    if (Filter(song, keys, terms) is { } match) songs.Add(match);
                }
                if (songs.Count > 0) result.Add(SongPack.Create(pack.Id, pack.Name, pack.Kind, songs.ToArray(), this));
            }
        }
        return result.ToArray();
    }

    private SongGroup? Filter(SongGroup group, int keys, SongTerm[] terms)
    {
        if (keys == 0 && terms.Length == 0) return group;
        var ids = Array.FindAll(group.Charts, id =>
        {
            var chart = Charts[id];
            if (keys != 0 && chart.Metadata.PlayKeys != keys) return false;
            foreach (var term in terms)
                if (!term.Matches(chart)) return false;
            return true;
        });
        if (ids.Length == group.Charts.Length) return group;
        return ids.Length > 0 ? group with { Charts = ids } : null;
    }

    public SongGroup[] Query(string search, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        CancellationToken token = default, int pack = -1)
    {
        var words = SongTerm.Split(search);
        var recent = history.Recent;
        var favourites = history.Favourites;
        List<SongGroup> matches = [];
        foreach (var group in pack >= 0 ? Packs[pack].Songs : Groups)
        {
            token.ThrowIfCancellationRequested();
            if (shelf == SongShelf.Favourites && !favourites.Contains(group.Key) ||
                shelf == SongShelf.Recent && !recent.ContainsKey(group.Key)) continue;
            if (Filter(group, keys, words) is { } match) matches.Add(match);
        }
        ChartMetadata First(SongGroup g) => Charts[g.Charts[0]].Metadata;
        var sorted = order switch
        {
            SongOrder.Artist => matches.OrderBy(g => First(g).Artist, StringComparer.OrdinalIgnoreCase),
            SongOrder.Bpm => matches.OrderBy(g => First(g).CommonBpm ?? First(g).InitialBpm),
            SongOrder.Length => matches.OrderBy(g => LengthMs(First(g))),
            SongOrder.Difficulty => matches.OrderBy(g => g.Charts.Max(i => Level(Charts[i].Metadata))),
            _ when shelf == SongShelf.Recent => matches.OrderByDescending(g => recent[g.Key]),
            _ => null
        };
        token.ThrowIfCancellationRequested();
        return sorted?.ToArray() ?? matches.ToArray();
    }

    public static double LengthMs(ChartMetadata m) =>
        m.PlayableLengthMs ?? m.EndTimeMs ?? Math.Max(0, m.Osu?.Stable?.TotalTimeMs ?? 0);

    public static double Level(ChartMetadata m)
    {
        if (m.Osu?.StarRating is > 0 and var stars) return stars;
        if (int.TryParse(m.PlayLevel, out int level)) return level;
        return m.Osu?.OverallDifficulty ?? 0;
    }

}
