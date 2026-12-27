using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

public enum SongOrder { Title, Artist, Bpm, Length, Difficulty, Creator, Source, Added, Ranked, LastPlayed, Submitted }

internal static class SongOrdering
{
    public static bool Separate(SongOrder order, PackKind kind) =>
        order == SongOrder.Difficulty || kind is PackKind.Stars or PackKind.Grade ||
        (kind == PackKind.LastPlayed && order == SongOrder.LastPlayed);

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
