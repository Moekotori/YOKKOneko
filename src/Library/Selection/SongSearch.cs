using System.Buffers;
using YokkoNeko.Core;
using Candidates = YokkoNeko.Library.Selection.SongPostings.Candidates;

namespace YokkoNeko.Library.Selection;

// Owned by one immutable SongIndex. Only the fixed browse views and single-difficulty
// projections are cached. Typed queries, favourites and recent plays never accumulate.
internal sealed class SongSearch
{
    private readonly SongIndex index;
    private readonly SongPostings? postings;
    private readonly SongGroup[]?[] views = new SongGroup[15][];
    private readonly SongGroup?[] singles;

    public SongSearch(SongIndex index, CancellationToken token)
    {
        this.index = index;
        views[0] = index.Groups;
        singles = new SongGroup[index.Charts.Length];
        if (index.Charts.Length >= 512) postings = new(index.Charts, token);
    }

    public SongGroup[] Query(string search, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        CancellationToken token, int pack)
    {
        token.ThrowIfCancellationRequested();
        var terms = SongTerm.Split(search);
        var all = pack < 0 ? index.Groups : index.Packs[pack].Songs;
        int slot = pack < 0 && terms.Length == 0 && shelf == SongShelf.All && keys is 0 or 4 or 7 &&
            order is >= SongOrder.Title and <= SongOrder.Difficulty
            ? (keys == 0 ? 0 : keys == 4 ? 5 : 10) + (int)order : -1;
        if (slot >= 0 && Volatile.Read(ref views[slot]) is { } cached) return cached;

        var shelves = history.Shelves;
        SongGroup[] matches;
        // All sorts of one key mode share the same filtered groups. A song with
        // several matching difficulties should only need one projection.
        if (slot >= 0 && keys != 0 && order != SongOrder.Title)
            matches = Query("", keys, SongShelf.All, SongOrder.Title, history, token, -1);
        else if (terms.Length == 0 && keys == 0 && shelf is SongShelf.All or SongShelf.Packs)
            matches = all;
        else
        {
            using var candidates = postings?.Select(terms, keys, token, out terms) ?? default;
            var buffer = ArrayPool<SongGroup>.Shared.Rent(all.Length);
            int count = 0;
            try
            {
                // Global chart IDs are contiguous in group order. Pack membership can be
                // sparse and differently ordered, so only skip whole groups outside packs.
                for (int i = 0; i < all.Length; i++)
                {
                    token.ThrowIfCancellationRequested();
                    if (pack < 0)
                    {
                        int first = candidates.Next(all[i].Charts[0]);
                        if (first >= index.Charts.Length) break;
                        i = index.GroupOf(first).Id;
                    }
                    var group = all[i];
                    if (shelf == SongShelf.Favourites && !shelves.Favourites.Contains(shelves.Key(index, group.Id)) ||
                        shelf == SongShelf.Recent && !shelves.Recent.ContainsKey(shelves.Key(index, group.Id))) continue;
                    if (Filter(group, keys, terms, candidates) is { } match) buffer[count++] = match;
                }
                matches = buffer.AsSpan(0, count).ToArray();
            }
            finally
            {
                Array.Clear(buffer, 0, count);
                ArrayPool<SongGroup>.Shared.Return(buffer);
            }
        }

        token.ThrowIfCancellationRequested();
        var result = Sort(matches, order, shelf, shelves);
        token.ThrowIfCancellationRequested();
        return slot < 0 ? result : Interlocked.CompareExchange(ref views[slot], result, null) ?? result;
    }

    private SongGroup[] Sort(SongGroup[] matches, SongOrder order, SongShelf shelf, SongShelves shelves)
    {
        var sorted = order switch
        {
            SongOrder.Artist => matches.OrderBy(g => First(g).Artist, StringComparer.OrdinalIgnoreCase),
            SongOrder.Bpm => matches.OrderBy(g => First(g).CommonBpm ?? First(g).InitialBpm),
            SongOrder.Length => matches.OrderBy(g => SongIndex.LengthMs(First(g))),
            SongOrder.Difficulty => matches.OrderBy(MaxLevel),
            _ when shelf == SongShelf.Recent => matches.OrderByDescending(g => shelves.Recent[shelves.Key(index, g.Id)]),
            _ => null
        };
        return sorted?.ToArray() ?? matches;
    }

    private ChartMetadata First(SongGroup group) => index.Charts[group.Charts[0]].Metadata;

    private double MaxLevel(SongGroup group)
    {
        double max = double.NegativeInfinity;
        foreach (int id in group.Charts) max = Math.Max(max, SongIndex.Level(index.Charts[id].Metadata));
        return max;
    }

    public SongPack[] QueryPacks(string search, int keys, PackKind kind, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var words = SongTerm.Split(search);
        if (words.Length == 0 && keys == 0 && kind == PackKind.All) return index.Packs;
        var checks = words;
        using var candidates = postings?.Select(words, keys, token, out checks) ?? default;
        List<SongPack> result = [];
        foreach (var pack in index.Packs)
        {
            token.ThrowIfCancellationRequested();
            if (kind != PackKind.All && kind != pack.Kind || keys == 4 && pack.Four == 0 || keys == 7 && pack.Seven == 0)
                continue;
            var terms = Remaining(words, pack.Name);
            if (terms.Length == 0 && keys == 0) { result.Add(pack); continue; }
            // A term satisfied by the pack name must not exclude its songs from the bitmap.
            var mask = terms == words ? candidates : default;
            if (terms == words) terms = checks;
            if (pack.Songs.Length == 1)
            {
                var only = Filter(pack.Songs[0], keys, terms, mask);
                if (only != null) result.Add(ReferenceEquals(only, pack.Songs[0]) ? pack :
                    SongPack.Create(pack.Id, pack.Name, pack.Kind, [only], index));
                continue;
            }
            List<SongGroup>? songs = null;
            for (int i = 0; i < pack.Songs.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                var song = pack.Songs[i];
                var match = Filter(song, keys, terms, mask);
                if (songs == null && ReferenceEquals(song, match)) continue;
                if (songs == null)
                {
                    songs = new(i + 1);
                    songs.AddRange(pack.Songs.AsSpan(0, i));
                }
                if (match != null) songs.Add(match);
            }
            if (songs == null) result.Add(pack);
            else if (songs.Count > 0) result.Add(SongPack.Create(pack.Id, pack.Name, pack.Kind, songs.ToArray(), index));
        }
        return result.ToArray();
    }

    private static SongTerm[] Remaining(SongTerm[] words, string name)
    {
        List<SongTerm>? remaining = null;
        for (int i = 0; i < words.Length; i++)
        {
            if (words[i].Plain && name.Contains(words[i].Text, StringComparison.OrdinalIgnoreCase))
            {
                if (remaining != null) continue;
                if (words.Length == 1) return [];
                remaining = new(words.Length - 1);
                remaining.AddRange(words.AsSpan(0, i));
            }
            else remaining?.Add(words[i]);
        }
        return remaining?.ToArray() ?? words;
    }

    private SongGroup? Filter(SongGroup group, int keys, SongTerm[] terms, Candidates candidates)
    {
        var ids = group.Charts;
        int[]? rented = null;
        Span<int> kept = ids.Length <= 32 ? stackalloc int[ids.Length] :
            (rented = ArrayPool<int>.Shared.Rent(ids.Length));
        try
        {
            int count = 0;
            foreach (int id in ids)
            {
                if (!candidates.Contains(id)) continue;
                var chart = index.Charts[id];
                if (keys != 0 && chart.Metadata.PlayKeys != keys) continue;
                int i = 0;
                while (i < terms.Length && terms[i].Matches(chart)) i++;
                if (i == terms.Length) kept[count++] = id;
            }
            if (count == 0) return null;
            if (count == ids.Length) return group;
            if (count == 1)
            {
                ref var single = ref singles[kept[0]];
                if (Volatile.Read(ref single) is { } cached) return cached;
                var row = group with { Charts = [kept[0]] };
                return Interlocked.CompareExchange(ref single, row, null) ?? row;
            }
            return group with { Charts = kept[..count].ToArray() };
        }
        finally
        {
            if (rented != null) ArrayPool<int>.Shared.Return(rented);
        }
    }
}
