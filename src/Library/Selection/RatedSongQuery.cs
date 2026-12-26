using System.Diagnostics;

namespace YokkoNeko.Library.Selection;

public sealed record SongPage(SongGroup[] Groups, SongPack[] Packs, int Done = 0, int Total = 0);

// First narrow the immutable metadata index, then evaluate only the surviving
// difficulties. A large first-time star sort publishes usable batches.
public sealed class RatedSongQuery(SongIndex index, SongStars stars)
{
    public SongPage Run(string text, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        int pack, PackKind kind, CancellationToken token, IProgress<SongPage>? progress = null)
    {
        bool browse = shelf == SongShelf.Packs && pack < 0;
        bool sort = !browse && order == SongOrder.Difficulty;
        var terms = SongTerm.Split(text);
        var limits = Array.FindAll(terms, t => t.Field == "stars");
        if (limits.Length != 0)
            text = string.Join(' ', terms.Where(t => t.Field != "stars").Select(t => t.Text));
        var result = browse
            ? new SongPage([], index.QueryPacks(text, keys, kind, token))
            : new SongPage(index.Query(text, keys, shelf, sort ? SongOrder.Title : order, history, token, pack), []);
        if (limits.Length == 0 && !sort) return result;

        var groups = browse ? result.Packs.SelectMany(p => p.Songs) : result.Groups;
        var pending = groups.SelectMany(g => g.Charts).Where(stars.Pending).Distinct().ToArray();
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < pending.Length; i++)
        {
            stars.Resolve(pending[i], token);
            if (progress == null || i + 1 == pending.Length || timer.ElapsedMilliseconds < 1500) continue;
            progress.Report(Project() with { Done = i + 1, Total = pending.Length });
            timer.Restart();
        }
        return Project();

        SongPage Project()
        {
            if (!browse)
            {
                var songs = Filter(result.Groups);
                if (sort) songs = songs.OrderBy(g => Value(g.Charts[^1])).ToArray();
                return new(songs, []);
            }
            List<SongPack> packs = [];
            foreach (var row in result.Packs)
            {
                var songs = Filter(row.Songs);
                if (songs.Length > 0) packs.Add(SongPack.Create(row.Id, row.Name, row.Kind, songs, index));
            }
            return new([], packs.ToArray());
        }

        SongGroup[] Filter(SongGroup[] rows)
        {
            List<SongGroup> matches = [];
            foreach (var group in rows)
            {
                token.ThrowIfCancellationRequested();
                var ids = limits.Length == 0 ? group.Charts : Array.FindAll(group.Charts, Accept);
                if (ids.Length == 0) continue;
                if (sort && ids.Length > 1) ids = ids.OrderBy(Value).ToArray();
                matches.Add(ids == group.Charts ? group : group with { Charts = ids });
            }
            return matches.ToArray();
        }

        double Value(int id) => stars.Get(id)?.Difficulty.Stars ?? double.PositiveInfinity;
        bool Accept(int id)
        {
            double value = Value(id);
            foreach (var limit in limits)
                if (!limit.MatchesNumber(value)) return false;
            return true;
        }
    }
}
