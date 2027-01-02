using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Replays;

// Only the selection leaderboard combines sources. Personal records, grades and rivals
// continue to use the original score store and never receive an imported result.
public readonly record struct Standing(LocalScore? Local, ReplayRow? Recording, bool Best)
{
    public int Score => Local?.Score ?? Recording?.Header.Summary?.Score ?? -1;
    public string DisplayGrade => Local?.Grade ?? (Recording?.Header switch
    {
        { Failed: true } => "F",
        { Summary.Accuracy: double accuracy and >= 0 and <= 1 } => LocalScore.GradeFor(accuracy),
        _ => "—"
    });
    public long Played => Local?.Played ?? Recording!.Played;
}

public sealed class ChartRecordings
{
    private readonly ReplayRow[] newest, ranked;
    public int Count => newest.Length;
    public bool Contains(string path) => Array.Exists(newest, row => row.File == path);
    public bool CanRace(string path) => Array.Exists(newest, row => !row.Local && !row.Header.Failed && row.File == path);

    // Built on the scanning worker. The archive is already ordered by time and digest.
    internal ChartRecordings(ReplayRow[] rows)
    {
        newest = rows;
        ranked = rows.Length <= 1 ? rows :
            rows.OrderByDescending(row => row.Header.Summary?.Score ?? -1).ToArray();
    }

    public (Standing[] Rows, int Total) Page(IReadOnlyList<LocalScore> scores, bool recent, int first,
        int size, int scratchLanes = 0, IReadOnlySet<string>? removed = null)
    {
        first = Math.Max(0, first);
        size = Math.Clamp(size, 1, 50);
        var files = recent ? newest : ranked;
        if (scores.Count == 0 && scratchLanes == 0 && removed == null)
        {
            // A newly mounted chart can have a long history and no local plays yet.
            var visible = new Standing[Math.Clamp(files.Length - first, 0, size)];
            for (int i = 0; i < visible.Length; ++i)
                visible[i] = new(null, files[first + i], false);
            return (visible, files.Length);
        }

        var local = scores.Reverse().OrderByDescending(s => recent ? s.Played : s.Score).ToArray();
        var best = recent ? scores.Reverse().MaxBy(s => s.Score) : local.FirstOrDefault();
        // A linked trace already has a play button. Standalone recordings may also
        // have been removed from the standings without deleting the replay file.
        var linked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var score in local)
            if (!string.IsNullOrEmpty(score.ReplayId)) linked.Add(score.ReplayId + ".ynr");

        var page = new List<Standing>(size);
        int next = 0, total = 0;
        foreach (var row in files)
        {
            if (removed?.Contains(Path.GetFileName(row.File)) == true) continue;
            if (row.Local && linked.Contains(row.Name)) continue;
            if (scratchLanes > 0 && row.Header.Source == ReplaySource.Neko && row.Keys != scratchLanes) continue;
            var entry = new Standing(null, row, false);
            while (next < local.Length && (recent ? local[next].Played >= entry.Played : local[next].Score >= entry.Score))
                AddLocal(local[next++]);
            Add(entry);
        }
        while (next < local.Length) AddLocal(local[next++]);
        return ([.. page], total);

        void AddLocal(LocalScore score) => Add(new(score, null, ReferenceEquals(score, best)));
        void Add(Standing entry)
        {
            if (total++ >= first && page.Count < size) page.Add(entry);
        }
    }
}
