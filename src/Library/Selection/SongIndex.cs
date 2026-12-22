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
    public SongPack[] Packs { get; } = [];
    private readonly int[] groupByChart;
    private readonly LibraryFile?[] covers;
    public SongGroup GroupOf(int chart) => Groups[groupByChart[chart]];
    public LibraryFile? CoverOf(int chart) => Charts[chart].Background ?? covers[groupByChart[chart]];

    public SongIndex(ScanResult scan, CancellationToken token = default) : this(scan.Sets, token)
    {
        Packs = SongPacks.Build(scan, this, token);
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
        var words = search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 && keys == 0 && kind == PackKind.All) return Packs;
        List<SongPack> result = [];
        foreach (var pack in Packs)
        {
            token.ThrowIfCancellationRequested();
            if (kind != PackKind.All && kind != pack.Kind || keys == 4 && pack.Four == 0 || keys == 7 && pack.Seven == 0)
                continue;
            var terms = words.Length == 0 ? words : Array.FindAll(words,
                w => !pack.Name.Contains(w, StringComparison.OrdinalIgnoreCase));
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

    private SongGroup? Filter(SongGroup group, int keys, string[] terms)
    {
        if (keys == 0 && terms.Length == 0) return group;
        var ids = Array.FindAll(group.Charts, id =>
        {
            var chart = Charts[id];
            if (keys != 0 && chart.Metadata.Keys != keys) return false;
            foreach (string word in terms)
                if (!MatchesWord(chart.Metadata, word) && !chart.FormatName.Contains(word, StringComparison.OrdinalIgnoreCase))
                    return false;
            return true;
        });
        if (ids.Length == group.Charts.Length) return group;
        return ids.Length > 0 ? group with { Charts = ids } : null;
    }

    public SongGroup[] Query(string search, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        CancellationToken token = default, int pack = -1)
    {
        var words = search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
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
            SongOrder.Length => matches.OrderBy(g => First(g).PlayableLengthMs ?? First(g).EndTimeMs),
            SongOrder.Difficulty => matches.OrderBy(g => g.Charts.Max(i => Level(Charts[i].Metadata))),
            _ when shelf == SongShelf.Recent => matches.OrderByDescending(g => recent[g.Key]),
            _ => null
        };
        token.ThrowIfCancellationRequested();
        return sorted?.ToArray() ?? matches.ToArray();
    }

    public static double Level(ChartMetadata m)
    {
        if (m.Osu?.StarRating is > 0 and var stars) return stars;
        if (int.TryParse(m.PlayLevel, out int level)) return level;
        return m.Osu?.OverallDifficulty ?? 0;
    }

    private static bool MatchesWord(ChartMetadata m, string word)
    {
        bool Has(string? s) => s?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;
        return Has(m.Title) || Has(m.TitleUnicode) || Has(m.Artist) || Has(m.ArtistUnicode) ||
            Has(m.Difficulty) || Has(m.Creator) || Has(m.Osu?.Tags) || Has(m.Osu?.Source) ||
            word.Equals(m.Keys == 4 ? "4k" : "7k", StringComparison.OrdinalIgnoreCase);
    }
}
