using YokkoNeko.Import.Replays;

namespace YokkoNeko.Library.Replays;

public enum ReplayStatus { Ready, Missing, Incompatible }
public enum ReplayFilter { All, Current, Ready, Pending, Local }

public sealed record ReplayRow(string File, string Name, ReplayHeader Header, long Played, bool Local,
    int Chart, string Title, string Difficulty, int Keys, ReplayStatus Status)
{
    public string Game => Header.Source switch
    {
        ReplaySource.Osu => "osu!mania", ReplaySource.Quaver => "Quaver",
        ReplaySource.Malody => "Malody", ReplaySource.Etterna => "Etterna",
        ReplaySource.Beatoraja => "beatoraja", ReplaySource.Yokko => "YOKKO (.ykr)",
        _ => "YOKKO"
    };

    internal bool Matches(string term) => Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Difficulty.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Header.Player.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Header.ChartKey.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Game.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Header.Rules.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Header.Mods.Contains(term, StringComparison.OrdinalIgnoreCase);
}

// A shelf belongs to one immutable chart snapshot. Never add imported plays to
// SongHistory: source scoring rules, player identities and local PBs differ.
public sealed class ReplayShelf
{
    private readonly Dictionary<int, ChartRecordings> byChart = [];
    private readonly ReplayRow[] rows;
    public int Count => rows.Length;
    public int Ready { get; }
    public ChartRecordings? Recordings(int index) => byChart.GetValueOrDefault(index);
    public int ForChart(int index) => Recordings(index)?.Count ?? 0;
    internal ReplayRow? Find(string path) => Array.Find(rows, row => row.File == path);

    internal ReplayShelf(ReplayArchive archive, IndexedChart[] charts, CancellationToken token)
    {
        var matches = new ReplayMatches(charts, archive.Items.Select(e => e.Header), token);
        rows = new ReplayRow[archive.Count];
        int at = 0;
        foreach (var item in archive.Items.OrderByDescending(x => x.Played).ThenBy(x => x.Digest, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            var header = item.Header;
            int index = matches.Find(header);
            var chart = index < 0 ? null : charts[index].Metadata;
            var status = chart == null ? ReplayStatus.Missing :
                ReplayMatches.Fits(header, chart) ? ReplayStatus.Ready : ReplayStatus.Incompatible;
            if (status == ReplayStatus.Ready) Ready++;
            var title = string.IsNullOrWhiteSpace(chart?.TitleUnicode) ? chart?.Title : chart.TitleUnicode;
            rows[at++] = new(archive.Location(item), item.Name, header, item.Played, item.Local, index,
                title ?? header.Summary?.Title ?? "", chart?.Difficulty ?? header.Summary?.Difficulty ?? "",
                header.Keys ?? chart?.LaneCount ?? 0, status);
        }
        foreach (var group in rows.Where(row => row.Status == ReplayStatus.Ready).GroupBy(row => row.Chart))
        {
            token.ThrowIfCancellationRequested();
            byChart.Add(group.Key, new(group.ToArray()));
        }
    }

    public (ReplayRow[] Rows, int Total) Page(ReplayFilter filter, int current, string search,
        int first, int size, CancellationToken token = default)
    {
        first = Math.Max(0, first);
        size = Math.Clamp(size, 1, 50);
        var terms = search.Split(' ', 8, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        List<ReplayRow> page = new(size);
        int total = 0;
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (filter == ReplayFilter.Current && (current < 0 || row.Chart != current) ||
                filter == ReplayFilter.Ready && row.Status != ReplayStatus.Ready ||
                filter == ReplayFilter.Pending && row.Status == ReplayStatus.Ready ||
                filter == ReplayFilter.Local && !row.Local) continue;
            bool matches = true;
            foreach (string term in terms)
                if (!row.Matches(term)) { matches = false; break; }
            if (!matches) continue;
            if (total++ >= first && page.Count < size) page.Add(row);
        }
        return ([.. page], total);
    }
}
