using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

public readonly record struct RotationChoice(int Index, string Reason, string Focus = "");

// A frozen selection, independent of subsequent changes to favourites and
// "unplayed". Only starting a chart consumes it. Never parse a map for a card.
public sealed class SongRotation(IndexedChart[] charts, SongGroup[] filtered, SongStars stars,
    LocalScore[] history, bool autoScratch)
{
    private sealed record Pool(Entry[] Entries, string Focus);
    private readonly record struct Entry(int Index, bool Fresh, bool Weak);
    private Pool? pool;

    public RotationChoice[] Offer(int current, int[] played, CancellationToken token = default)
    {
        var choices = new List<RotationChoice>(3);
        var skip = played.ToHashSet();
        skip.Add(current);
        var available = Volatile.Read(ref pool);
        if (available == null)
        {
            available = Build(current, token);
            Interlocked.CompareExchange(ref pool, available, null);
        }

        var origin = charts[current].Metadata;
        double rated = stars.Get(current)?.Difficulty.Stars ?? 0;
        double level = SongIndex.Level(origin);
        int focus = PatternTags.Parse(available.Focus);
        // Reserve the rarest card first. Ties and fallback slots are sampled
        // uniformly without sorting or shuffling the whole library.
        if (focus > 0) Choose("weak");
        Choose("near");
        Choose("fresh");
        while (choices.Count < 3 && Choose("random")) { }
        return choices.OrderBy(c => c.Reason switch { "near" => 0, "weak" => 1, "fresh" => 2, _ => 3 }).ToArray();

        bool Choose(string reason)
        {
            double best = double.PositiveInfinity;
            int picked = -1, ties = 0;
            foreach (var item in available.Entries)
            {
                token.ThrowIfCancellationRequested();
                int id = item.Index;
                if (skip.Contains(id)) continue;
                double rank = 0;
                if (reason == "weak")
                {
                    if (!(stars.Tags.Pending(id) ? item.Weak : stars.Tags.Contains(id, focus))) continue;
                }
                else if (reason == "fresh" && !item.Fresh) continue;
                else if (reason == "near")
                {
                    var m = charts[id].Metadata;
                    if (rated > 0 && stars.Get(id)?.Difficulty.Stars is > 0 and var difficulty)
                        rank = Math.Abs(rated - difficulty) / rated;
                    else if (level > 0 && m.Format == origin.Format && Unit(origin) == Unit(m) && SongIndex.Level(m) > 0)
                        rank = Math.Abs(level - SongIndex.Level(m)) / level;
                    else continue;
                    if (rank > .20) continue;
                }
                if (rank > best) continue;
                if (rank < best) { best = rank; ties = 0; }
                if (Random.Shared.Next(++ties) == 0) picked = id;
            }
            if (picked < 0) return false;
            skip.Add(picked);
            choices.Add(new(picked, reason, reason == "weak" ? available.Focus : ""));
            return true;
        }
    }

    private static int Unit(ChartMetadata m) => m.Osu?.StarRating > 0 ? 1 : m.Osu != null ? 2 : 3;

    private Pool Build(int first, CancellationToken token)
    {
        var origin = charts[first].Metadata;
        var layout = origin.Bms(autoScratch);
        int keys = layout == default ? origin.PlayKeys : layout.Lanes;
        string focus = SkillStats.Read(history, keys, stars.Algorithm).LastOrDefault(r => r.Highlight < 0)?.Name ?? "";
        var played = new HashSet<string>(StringComparer.Ordinal);
        var weak = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in history)
        {
            token.ThrowIfCancellationRequested();
            played.Add(row.Chart);
            if (focus != "" && row.Keys == keys && row.StarSystem == stars.Algorithm &&
                (focus == "LN" ? row.HoldRatio >= SkillStats.LongNoteRatio :
                 row.Pattern.HasValue && SkillStats.NameFor(row.Pattern.Value, keys) == focus))
                weak.Add(row.Chart);
        }
        var entries = new List<Entry>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { SongHistory.Identity(charts[first]) };
        foreach (var group in filtered)
        foreach (int id in group.Charts)
        {
            token.ThrowIfCancellationRequested();
            var chart = charts[id];
            if (chart.Metadata.Keys != origin.Keys || chart.Metadata.Bms(autoScratch).Manual != layout.Manual) continue;
            string key = SongHistory.Identity(chart);
            if (!seen.Add(key)) continue;
            entries.Add(new(id, !played.Contains(key) && SongGrouping.Played(chart, null) == 0, weak.Contains(key)));
        }
        return new(entries.ToArray(), focus);
    }
}
