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
    private readonly bool[]? placeholders;
    private readonly SongGroup[]?[] views = new SongGroup[15][];

    internal int ReusedTextRows => postings?.ReusedRows ?? 0;

    public SongSearch(SongIndex index, CancellationToken token, SongSearch? previous = null)
    {
        this.index = index;
        placeholders = SongPlaceholders.Find(index.Charts, token);
        views[0] = Visible(index.Groups, token);
        if (index.Charts.Length >= 512)
            postings = new(index.Charts, token, previous?.postings);
    }

    private SongGroup[] Visible(SongGroup[] groups, CancellationToken token) =>
        placeholders == null ? groups : RatedGroups.Filter(index, groups, id => !placeholders[id], token);

    public SongGroup[] Query(SongTerm[] terms, int keys, SongShelf shelf, SongOrder order, SongHistory history,
        CancellationToken token, int pack, SongGroup[]? scope = null)
    {
        token.ThrowIfCancellationRequested();
        var all = pack < 0 ? index.Groups : scope ?? index.Packs[pack].Songs;
        int browseSlot = pack < 0 && shelf == SongShelf.All && keys is 0 or 4 or 7 &&
            order is >= SongOrder.Title and <= SongOrder.Difficulty
            ? (keys == 0 ? 0 : keys == 4 ? 5 : 10) + (int)order : -1;
        int slot = terms.Length == 0 ? browseSlot : -1;
        if (slot >= 0 && Volatile.Read(ref views[slot]) is { } cached) return cached;

        var shelves = history.Shelves;
        SongGroup[] matches;
        // All sorts of one key mode share the same filtered groups. A song with
        // several matching difficulties should only need one projection.
        if (slot >= 0 && keys != 0 && order != SongOrder.Title)
            matches = Query([], keys, SongShelf.All, SongOrder.Title, history, token, -1);
        else if (terms.Length == 0 && keys == 0 && shelf is SongShelf.All or SongShelf.Packs)
            matches = pack < 0 ? views[0]! : Visible(all, token);
        else
        {
            var hidden = SongPlaceholders.Requested(terms) ? null : placeholders;
            using var candidates = postings?.Select(terms, keys, token, out terms) ?? default;
            // A first letter can match the format of the entire library. Reuse the
            // normal browse view, including its order, without projecting any rows.
            if (candidates.MatchesAllForKeys && hidden == placeholders && slot < 0 && browseSlot >= 0)
                return Query([], keys, shelf, order, history, token, -1);
            var courses = CourseMembers(terms, history, token);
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
                    if (Filter(group, keys, terms, candidates, hidden, history, courses, token) is { } match) buffer[count++] = match;
                }
                if (slot < 0 && browseSlot >= 0 && order != SongOrder.Title &&
                    Volatile.Read(ref views[browseSlot]) is { } view &&
                    SongOrdering.InBrowseOrder(buffer.AsSpan(0, count), view, all.Length, token) is { } ordered)
                    return ordered;
                matches = buffer.AsSpan(0, count).ToArray();
            }
            finally
            {
                Array.Clear(buffer, 0, count);
                ArrayPool<SongGroup>.Shared.Return(buffer);
            }
        }

        token.ThrowIfCancellationRequested();
        var result = SongOrdering.Sort(index, matches, order, shelf, history, shelves);
        token.ThrowIfCancellationRequested();
        return slot < 0 ? result : Interlocked.CompareExchange(ref views[slot], result, null) ?? result;
    }

    public SongPack[] QueryPacks(SongTerm[] words, int keys, PackKind kind, CancellationToken token, SongPack[]? custom, SongHistory? history)
    {
        token.ThrowIfCancellationRequested();
        var hidden = SongPlaceholders.Requested(words) ? null : placeholders;
        if (hidden == null && words.Length == 0 && keys == 0 && kind == PackKind.All) return index.Packs;
        var checks = words;
        using var candidates = postings?.Select(words, keys, token, out checks) ?? default;
        if (candidates.MatchesAllForKeys) words = [];
        var courses = CourseMembers(words, history, token);
        List<SongPack> result = [];
        foreach (var pack in custom ?? index.Packs)
        {
            token.ThrowIfCancellationRequested();
            if (kind != PackKind.All && kind != pack.Kind || keys == 4 && pack.Four == 0 ||
                keys == 5 && pack.Five == 0 || keys == 7 && pack.Seven == 0)
                continue;
            var terms = Remaining(words, pack.Name);
            if (hidden == null && terms.Length == 0 && keys == 0) { result.Add(pack); continue; }
            // A term satisfied by the pack name must not exclude its songs from the bitmap.
            var mask = terms == words ? candidates : default;
            if (terms == words) terms = checks;
            var songs = FilterPack(pack.Songs, keys, terms, mask, hidden, history, courses, token);
            if (songs == pack.Songs) result.Add(pack);
            else if (songs.Length > 0) result.Add(SongPack.Create(pack.Id, pack.Name, pack.Kind, songs, index));
        }
        return result.ToArray();
    }

    private IReadOnlySet<int>? CourseMembers(SongTerm[] terms, SongHistory? history, CancellationToken token) =>
        Array.Exists(terms, static t => t.Field == "dan") ? index.Courses.Members(index.Charts, history?.Root, token) : null;

    private SongGroup[] FilterPack(SongGroup[] songs, int keys, SongTerm[] terms, Candidates mask, bool[]? hidden,
        SongHistory? history, IReadOnlySet<int>? courses, CancellationToken token)
    {
        SongGroup[]? buffer = null;
        int count = 0;
        try
        {
            for (int i = 0; i < songs.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                var song = songs[i];
                var match = Filter(song, keys, terms, mask, hidden, history, courses, token);
                if (buffer == null)
                {
                    if (ReferenceEquals(song, match)) continue;
                    if (songs.Length == 1) return match == null ? [] : [match];
                    buffer = ArrayPool<SongGroup>.Shared.Rent(songs.Length);
                    songs.AsSpan(0, i).CopyTo(buffer);
                    count = i;
                }
                if (match != null) buffer[count++] = match;
            }
            return buffer == null ? songs : buffer.AsSpan(0, count).ToArray();
        }
        finally
        {
            if (buffer != null)
            {
                Array.Clear(buffer, 0, count);
                ArrayPool<SongGroup>.Shared.Return(buffer);
            }
        }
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

    private SongGroup? Filter(SongGroup group, int keys, SongTerm[] terms, Candidates candidates, bool[]? hidden,
        SongHistory? history, IReadOnlySet<int>? courses, CancellationToken token)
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
                if (!candidates.Contains(id) || hidden?[id] == true) continue;
                if (candidates.Indexed && (terms.Length == 0 || candidates.Confirmed(id)))
                {
                    kept[count++] = id;
                    continue;
                }
                var chart = index.Charts[id];
                if (!candidates.Indexed && keys != 0 && chart.Metadata.Keys != keys) continue;
                int i = 0;
                for (; i < terms.Length; i++)
                {
                    var term = terms[i];
                    if (term.Field == "dan")
                    {
                        if (!term.MatchesNumber(courses!.Contains(id) ? 1 : 0)) break;
                    }
                    else if (term.Visual)
                    {
                        if (index.Visuals.NeedsRead(id, term.Field == "video")) index.Visuals.Resolve(id, token);
                        if (!term.MatchesNumber(index.Visuals.Value(id, term.Field))) break;
                    }
                    else if (!term.Matches(chart, history)) break;
                }
                if (i == terms.Length) kept[count++] = id;
            }
            if (count == 0) return null;
            if (count == ids.Length) return group;
            if (count == 1) return index.Single(kept[0]);
            return group with { Charts = kept[..count].ToArray() };
        }
        finally
        {
            if (rented != null) ArrayPool<int>.Shared.Return(rented);
        }
    }
}
