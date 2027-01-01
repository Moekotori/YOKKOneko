using YokkoNeko.Core.Play;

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
    public static IEnumerable<KeyValuePair<string, int>> Flags(string query)
    {
        foreach (var t in SongTerm.Split(query))
            if (SongTerm.IsFlag(t.Field)) yield return new(t.Field, t.MatchesNumber(1) ? 1 : 0);
    }

    public static string ClearFlags(string query) => string.Join(' ', SongTerm.Split(query)
        .Where(t => !SongTerm.IsFlag(t.Field)).Select(t => t.QueryText));

    public static string WithFlag(string query, string field, int state) =>
        SongTerm.IsFlag(field)
            ? SongTerm.Replace(query, field, state switch { 1 => "yes", 0 => "no", _ => null })
            : query;

    public SongPage Run(string text, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        int pack, PackKind kind, CancellationToken token, IProgress<SongPage>? progress = null, SongGroup[]? scope = null)
    {
        token.ThrowIfCancellationRequested();
        bool browse = shelf == SongShelf.Packs && pack < 0;
        bool separate = !browse && SongOrdering.Separate(order, kind);
        bool sortStars = !browse && order == SongOrder.Difficulty;
        bool flat = pack < 0 && shelf == SongShelf.All;
        var terms = SongTerm.Split(text);
        static bool NeedsAnalysis(SongTerm term) => term.Visual || term.Field is "stars" or "sv" || SkillQuery.Handles(term);
        var limits = Array.FindAll(terms, NeedsAnalysis);
        if (limits.Length != 0)
            terms = Array.FindAll(terms, static t => !NeedsAnalysis(t));
        var custom = browse ? index.Grouping.Build(kind, stars, history, token) : null;
        var result = browse
            ? new SongPage([], index.Search.QueryPacks(terms, keys, kind, token, custom, history), Source: custom)
            : new SongPage(index.Search.Query(terms, keys, shelf, separate ? SongOrder.Title : order, history, token, pack, scope), []);
        if (limits.Length == 0 && !separate) return result;
        var skills = limits.Any(t => SkillRanges.Index(t.Field) > 0) ? new SkillQuery(index, stars, history, limits) : null;
        if (skills != null) limits = Array.FindAll(limits, t => !SkillQuery.Handles(t));
        var tags = limits.Any(t => t.Field == "pattern") ? stars.Tags : null;
        var msd = limits.Any(t => t.Field == "msd") ? stars.Etterna : null;
        var starLimits = Array.FindAll(limits, static t => t.Field == "stars");
        bool filterStars = starLimits.Length != 0;
        if (skills == null && limits.Length == 0 && !sortStars) return Project();
        bool needRating = sortStars || filterStars;
        if (sortStars && flat && terms.Length == 0 && skills == null && limits.Length == starLimits.Length &&
            stars.Order.Cached(keys) is { } sorted)
            return new(Filter(sorted), [], Standalone: true);
        if (needRating && result.Groups.Length >= 512 && result.Groups.Length * 8 >= index.Groups.Length)
            stars.PrepareImported(token);
        bool needSv = limits.Any(t => t.Field == "sv");
        var visual = Array.FindAll(limits, t => t.Visual);
        bool video = visual.Any(t => t.Field == "video");
        bool NeedsVisuals(int id) => visual.Length != 0 && index.Visuals.NeedsRead(id, video);
        bool NeedsStars(int id) => needRating && stars.NeedsRating(id) ||
            needSv && stars.Pending(id) && !stars.HasSv(id, history).HasValue;
        bool NeedsWork(int id) => NeedsVisuals(id) || skills != null || NeedsStars(id) ||
            msd?.Pending(id) == true || tags?.Pending(id) == true;
        // A few cold files near the start must not hide thousands of saved
        // matches. Count only unresolved rows in a large rating-only query.
        bool restore = needRating && skills == null && limits.Length == starLimits.Length &&
            stars.Mods.IsEmpty && index.Charts.Length >= 128;
        var pending = new List<int>();
        // A difficulty can belong to several packs. The flat catalog is already unique.
        bool[]? seen = null;
        void Collect(SongGroup[] groups)
        {
            foreach (var group in groups)
            {
                token.ThrowIfCancellationRequested();
                foreach (int id in group.Charts)
                {
                    if (restore && stars.NeedsRating(id)) stars.ResolveFilter(id, token, cachedOnly: true);
                    if (!NeedsWork(id)) continue;
                    // Don't open a chart for video, SV or skill analysis when an
                    // already known rating rules it out. Missing ratings still resolve.
                    if (filterStars && !stars.NeedsRating(id) && !MatchesStars(id)) continue;
                    if (browse || pack >= 0)
                    {
                        seen ??= new bool[index.Charts.Length];
                        if (seen[id]) continue;
                        seen[id] = true;
                    }
                    pending.Add(id);
                }
            }
        }
        if (browse)
            foreach (var row in result.Packs) Collect(row.Songs);
        else Collect(result.Groups);
        // Show the slider position or a large cold sort before any chart I/O.
        // A later page reorders newly rated charts and keeps the current selection.
        if (progress != null && skills == null && pending.Count > 0 &&
            (filterStars || sortStars && pending.Count >= 128))
            progress.Report(Project(partial: true) with { Total = pending.Count });
        void Resolve(int i)
        {
            token.ThrowIfCancellationRequested();
            int id = pending[i];
            if (NeedsVisuals(id)) index.Visuals.Resolve(id, token);
            if (MatchesVisuals(id))
            {
                if (NeedsStars(id)) stars.ResolveFilter(id, token);
                if (skills != null && Accept(id)) skills.Resolve(id, token);
                if (msd?.Pending(id) == true && Accept(id, skipPatterns: true, skipMsd: true)) msd.ResolveFilter(id, token);
                if (tags?.Pending(id) == true && Accept(id, skipPatterns: true)) tags.Resolve(id, stars.CalculatorFor(id), token);
            }
        }
        if (pending.Count == 0) return Project();
        void Report(int done) => progress!.Report(Project(partial: true) with { Done = done, Total = pending.Count });
        // Sunny builds dense arrays. Keep its peak lower, and leave media
        // inspection (which can open a separate source database) sequential.
        int limit = visual.Length != 0 ? 1 : stars.Algorithm == StarAlgorithm.Sunny ? 2 : 4;
        try
        {
            stars.Cache.Batch.Run(pending.Count, limit, Resolve, progress == null ? null : Report,
                filterStars ? 150 : 1500, token);
        }
        finally { stars.Cache.Flush(); }
        return Project();

        SongPage Project(bool partial = false) => BuildPage(partial) with { MatchedRates = skills?.Snapshot() };

        SongPage BuildPage(bool partial)
        {
            if (!browse)
            {
                var songs = Filter(result.Groups);
                if (!separate) return new(songs, []);
                var rows = sortStars
                    ? stars.Order.Sort(songs, stars, keys, flat,
                        !partial && terms.Length == 0 && limits.Length == 0 && skills == null, token)
                    : SongOrdering.Sort(index, RatedGroups.Separate(index, songs, token), order, shelf,
                        history, history.Shelves, individual: true);
                return new(rows, [], Standalone: true);
            }
            List<SongPack> packs = [];
            foreach (var row in result.Packs)
            {
                var songs = Filter(row.Songs);
                if (songs.Length > 0) packs.Add(songs == row.Songs ? row :
                    SongPack.Create(row.Id, row.Name, row.Kind, songs, index));
            }
            return new([], packs.ToArray(), Source: custom);
        }

        SongGroup[] Filter(SongGroup[] rows) => limits.Length == 0 && skills == null
            ? rows : RatedGroups.Filter(index, rows, id => skills?.Accepted(id) ?? Accept(id), token);

        bool MatchesStars(int id)
        {
            double value = stars.Value(id) ?? double.NaN;
            foreach (var limit in starLimits)
                if (!limit.MatchesNumber(value)) return false;
            return true;
        }

        bool MatchesVisuals(int id)
        {
            foreach (var term in visual)
                if (!term.MatchesNumber(index.Visuals.Value(id, term.Field))) return false;
            return true;
        }

        bool Accept(int id, bool skipPatterns = false, bool skipMsd = false)
        {
            if (filterStars && !MatchesStars(id)) return false;
            if (limits.Length == starLimits.Length) return true;
            foreach (var limit in limits)
            {
                if (limit.Field == "stars") continue;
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
                    _ => double.NaN
                };
                if (!limit.MatchesNumber(value)) return false;
            }
            return true;
        }
    }
}
