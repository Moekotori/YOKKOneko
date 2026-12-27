using System.Diagnostics;

namespace YokkoNeko.Library.Selection;

public sealed record SongPage(SongGroup[] Groups, SongPack[] Packs, int Done = 0, int Total = 0, SongPack[]? Source = null, bool Standalone = false)
{
    public IReadOnlyDictionary<int, double>? MatchedRates { get; init; }
}

// First narrow the immutable metadata index, then evaluate only the surviving
// difficulties. A large first-time star sort publishes usable batches.
public sealed class RatedSongQuery(SongIndex index, SongStars stars)
{
    public static string WithPattern(string query, string label) => SongTerm.WithPattern(query, label);
    public static int VisualFilter(string query, string field)
    {
        foreach (var t in SongTerm.Split(query))
            if (t.Visual && t.Field == field) return t.MatchesNumber(1) ? 1 : 0;
        return -1;
    }

    public static string WithVisualFilter(string query, string field, int state) =>
        field is "storyboard" or "video"
            ? SongTerm.Replace(query, field, state switch { 1 => "yes", 0 => "no", _ => null })
            : query;

    public SongPage Run(string text, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        int pack, PackKind kind, CancellationToken token, IProgress<SongPage>? progress = null, SongGroup[]? scope = null)
    {
        bool browse = shelf == SongShelf.Packs && pack < 0;
        bool separate = !browse && SongOrdering.Separate(order, kind);
        bool sortStars = !browse && order == SongOrder.Difficulty;
        var terms = SongTerm.Split(text);
        static bool NeedsAnalysis(SongTerm term) => term.Visual || term.Field is "stars" or "sv" || SkillQuery.Handles(term);
        var limits = Array.FindAll(terms, NeedsAnalysis);
        if (limits.Length != 0)
            text = string.Join(' ', terms.Where(t => !NeedsAnalysis(t)).Select(t => $"\"{t.Text}\""));
        var custom = browse ? SongGrouping.Build(index, kind, stars, history, token) : null;
        var result = browse
            ? new SongPage([], index.QueryPacks(text, keys, kind, token, custom, history), Source: custom)
            : new SongPage(index.Query(text, keys, shelf, separate ? SongOrder.Title : order, history, token, pack, scope), []);
        if (limits.Length == 0 && !separate) return result;
        var skills = limits.Any(t => SkillRanges.Index(t.Field) > 0) ? new SkillQuery(index, stars, history, limits) : null;
        if (skills != null) limits = Array.FindAll(limits, t => !SkillQuery.Handles(t));
        var tags = limits.Any(t => t.Field == "pattern") ? stars.Tags : null;
        var msd = limits.Any(t => t.Field == "msd") ? stars.Etterna : null;
        if (skills == null && limits.Length == 0 && !sortStars) return Project();

        var groups = browse ? result.Packs.SelectMany(p => p.Songs) : result.Groups;
        bool needRating = sortStars || limits.Any(t => t.Field == "stars");
        bool needSv = limits.Any(t => t.Field == "sv");
        var visual = Array.FindAll(limits, t => t.Visual);
        bool video = visual.Any(t => t.Field == "video");
        bool NeedsVisuals(int id) => visual.Length != 0 && index.Visuals.NeedsRead(id, video);
        bool NeedsStars(int id) => stars.Pending(id) && (needRating || needSv && !stars.HasSv(id, history).HasValue);
        var pending = groups.SelectMany(g => g.Charts)
            .Where(id => NeedsVisuals(id) || skills != null || NeedsStars(id) || msd?.Pending(id) == true || tags?.Pending(id) == true)
            .Distinct().ToArray();
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < pending.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            int id = pending[i];
            if (NeedsVisuals(id)) index.Visuals.Resolve(id, token);
            if (MatchesVisuals(id))
            {
                if (NeedsStars(id)) stars.Resolve(id, token);
                if (skills != null && Accept(id)) skills.Resolve(id, token);
                if (msd?.Pending(id) == true && Accept(id, skipPatterns: true, skipMsd: true)) msd.Resolve(id, token);
                if (tags?.Pending(id) == true && Accept(id, skipPatterns: true)) tags.Resolve(id, stars.CalculatorFor(id), token);
            }
            if (progress == null || i + 1 == pending.Length || timer.ElapsedMilliseconds < 1500) continue;
            progress.Report(Project() with { Done = i + 1, Total = pending.Length });
            timer.Restart();
        }
        return Project();

        SongPage Project() => BuildPage() with { MatchedRates = skills?.Snapshot() };

        SongPage BuildPage()
        {
            if (!browse)
            {
                var songs = Filter(result.Groups);
                if (!separate) return new(songs, []);
                var rows = songs.SelectMany(g => g.Charts.Select(id =>
                    g.Charts.Length == 1 ? g : g with { Charts = [id] })).ToArray();
                rows = sortStars
                    ? rows.OrderBy(g => Value(g.Charts[0])).ThenBy(g => index.Charts[g.Charts[0]].Metadata.Title,
                        StringComparer.OrdinalIgnoreCase).ToArray()
                    : SongOrdering.Sort(index, rows, order, shelf, history, history.Shelves, individual: true);
                return new(rows, [], Standalone: true);
            }
            List<SongPack> packs = [];
            foreach (var row in result.Packs)
            {
                var songs = Filter(row.Songs);
                if (songs.Length > 0) packs.Add(SongPack.Create(row.Id, row.Name, row.Kind, songs, index));
            }
            return new([], packs.ToArray(), Source: custom);
        }

        SongGroup[] Filter(SongGroup[] rows)
        {
            List<SongGroup> matches = [];
            foreach (var group in rows)
            {
                token.ThrowIfCancellationRequested();
                var ids = limits.Length == 0 && skills == null ? group.Charts :
                    Array.FindAll(group.Charts, id => skills?.Accepted(id) ?? Accept(id));
                if (ids.Length == 0) continue;
                matches.Add(ids == group.Charts ? group : group with { Charts = ids });
            }
            return matches.ToArray();
        }

        double Value(int id) => stars.Value(id) ?? double.PositiveInfinity;
        bool MatchesVisuals(int id)
        {
            foreach (var term in visual)
                if (!term.MatchesNumber(index.Visuals.Value(id, term.Field))) return false;
            return true;
        }

        bool Accept(int id, bool skipPatterns = false, bool skipMsd = false)
        {
            foreach (var limit in limits)
            {
                if (skipMsd && limit.Field == "msd") continue;
                if (limit.Field == "pattern")
                {
                    if (!skipPatterns && !tags!.Matches(id, limit)) return false;
                    continue;
                }
                double value = limit.Field switch
                {
                    "storyboard" or "video" => index.Visuals.Value(id, limit.Field),
                    "sv" => stars.HasSv(id, history) switch { true => 1, false => 0, null => double.NaN },
                    "msd" => msd!.Value(id) ?? double.NaN,
                    _ => Value(id)
                };
                if (!limit.MatchesNumber(value)) return false;
            }
            return true;
        }
    }
}
