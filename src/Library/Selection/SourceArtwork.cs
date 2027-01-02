namespace YokkoNeko.Library.Selection;

// Sample songs, not difficulties. Stable database summaries may need a deferred .osu read.
internal sealed class SourceArtwork
{
    private readonly List<IndexedChart> covers = [], deferred = [];
    private int known, unknown;

    public void Include(BeatmapSet set)
    {
        IndexedChart? lazy = null;
        foreach (var chart in set.Difficulties)
        {
            if (chart.Background != null)
            {
                Offer(covers, chart, ++known);
                return;
            }
            if (chart.Source == ChartSource.Local && chart.Sha256 == null) lazy ??= chart;
        }
        if (lazy != null) Offer(deferred, lazy, ++unknown);
    }

    private static void Offer(List<IndexedChart> items, IndexedChart chart, int seen)
    {
        if (items.Count < 8) items.Add(chart);
        else
        {
            int slot = Random.Shared.Next(seen);
            if (slot < items.Count) items[slot] = chart;
        }
    }

    public IndexedChart[] Sample()
    {
        var result = covers.Concat(deferred).ToArray();
        Random.Shared.Shuffle(result.AsSpan(0, covers.Count));
        Random.Shared.Shuffle(result.AsSpan(covers.Count));
        return result;
    }
}
