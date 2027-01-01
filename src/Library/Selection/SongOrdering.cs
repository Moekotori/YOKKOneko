using System.Buffers;
using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

public enum SongOrder { Title, Artist, Bpm, Length, Difficulty, Creator, Source, Added, Ranked, LastPlayed, Submitted }

internal static class SongOrdering
{
    public static bool Separate(SongOrder order, PackKind kind) =>
        order == SongOrder.Difficulty || kind is PackKind.Stars or PackKind.Grade ||
        (kind == PackKind.LastPlayed && order == SongOrder.LastPlayed);

    // Reuse an existing browse order for broad queries. Set aggregates cannot
    // change, but the first surviving difficulty supplies the artist and ties.
    public static SongGroup[]? InBrowseOrder(ReadOnlySpan<SongGroup> matches, SongGroup[] view,
        int groupCount, CancellationToken token)
    {
        if (matches.Length < 128 || matches.Length * 16 < groupCount) return null;
        var positions = ArrayPool<int>.Shared.Rent(groupCount);
        try
        {
            positions.AsSpan(0, groupCount).Fill(-1);
            for (int i = 0; i < matches.Length; i++) positions[matches[i].Id] = i;
            var result = new SongGroup[matches.Length];
            int next = 0;
            foreach (var group in view)
            {
                token.ThrowIfCancellationRequested();
                int at = positions[group.Id];
                if (at < 0) continue;
                if (group.Charts[0] != matches[at].Charts[0]) return null;
                result[next++] = matches[at];
            }
            return next == result.Length ? result : null;
        }
        finally { ArrayPool<int>.Shared.Return(positions); }
    }

    public static SongGroup[] Sort(SongIndex index, SongGroup[] matches, SongOrder order, SongShelf shelf,
        SongHistory history, SongShelves shelves, bool individual = false)
    {
        ChartMetadata First(SongGroup group) => index.Charts[group.Charts[0]].Metadata;
        long Added(SongGroup group) => SongGrouping.Added(index.Charts[group.Charts[0]]);

        // Evaluate each aggregate once per set. A key or text filter may only show some difficulties.
        T Max<T>(SongGroup group, Func<IndexedChart, T> value) where T : IComparable<T>
        {
            var ids = individual ? group.Charts : index.Groups[group.Id].Charts;
            var max = value(index.Charts[ids[0]]);
            for (int i = 1; i < ids.Length; i++)
            {
                var current = value(index.Charts[ids[i]]);
                if (current.CompareTo(max) > 0) max = current;
            }
            return max;
        }

        long Played(IndexedChart chart) => SongGrouping.Played(chart, history);
        var names = StringComparer.OrdinalIgnoreCase;
        var sorted = order switch
        {
            SongOrder.Artist => matches.OrderBy(g => First(g).Artist, names),
            SongOrder.Creator => matches.OrderBy(g => First(g).Creator, names),
            SongOrder.Source => matches.OrderBy(g => First(g).Osu?.Source ?? "", names),
            SongOrder.Added => matches.OrderByDescending(Added),
            SongOrder.Ranked => matches.OrderByDescending(g => First(g).Osu?.RankedUtcTicks ?? 0),
            SongOrder.Submitted => matches.OrderByDescending(g => First(g).Osu?.SubmittedUtcTicks ?? 0),
            SongOrder.LastPlayed => matches.OrderByDescending(g => Max(g, Played)),
            SongOrder.Bpm => matches.OrderBy(g => Max(g, static c => c.Metadata.CommonBpm ?? c.Metadata.InitialBpm ?? 0)),
            SongOrder.Length => matches.OrderBy(g => Max(g, static c => SongIndex.LengthMs(c.Metadata))),
            SongOrder.Difficulty => matches.OrderBy(g => Max(g, static c => SongIndex.Level(c.Metadata))),
            _ when shelf == SongShelf.Recent => matches.OrderByDescending(g => shelves.Recent[shelves.Key(index, g.Id)]),
            _ => null
        };
        return sorted?.ThenBy(g => First(g).Title, names).ThenByDescending(Added).ToArray() ?? matches;
    }
}
