using YokkoNeko.Core;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Replays;

// Index only requested hashes. Matching a folder of replays is one walk of the
// playable charts, even when many records belong to the same difficulty.
internal sealed class ReplayMatches
{
    private readonly Dictionary<string, List<int>?> candidates = new(StringComparer.OrdinalIgnoreCase);
    private readonly IndexedChart[] charts;

    public ReplayMatches(IndexedChart[] charts, IEnumerable<ReplayHeader> headers, CancellationToken token)
    {
        this.charts = charts;
        foreach (var header in headers) candidates.TryAdd(Digest(header), null);
        if (candidates.Count == 0) return;
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            var chart = charts[i];
            if (!PlayFiles.Supported(chart)) continue;
            Add(chart.OsuMd5, i);
            Add(chart.Metadata.ReplayKey, i);
            Add(chart.Sha256, i);
        }
    }

    private static string Digest(ReplayHeader header)
    {
        int dash = header.Source == ReplaySource.Neko ? header.ChartKey.LastIndexOf('-') : -1;
        return dash > 0 ? header.ChartKey[..dash] : header.ChartKey;
    }

    private void Add(string? key, int index)
    {
        if (key == null || !candidates.TryGetValue(key, out var list)) return;
        if (list == null) candidates[key] = list = [];
        if (list.Count == 0 || list[^1] != index) list.Add(index);
    }

    public int Find(ReplayHeader header, int selected = -1)
    {
        if (candidates.GetValueOrDefault(Digest(header)) is not { } matches) return -1;
        int found = -1;
        foreach (int index in matches)
        {
            var chart = charts[index];
            var meta = chart.Metadata;
            // Quaver can play osu!mania and Etterna maps directly and records
            // the host client's actual .osu MD5 / simfile difficulty key.
            if (header.Format is { } format && format != meta.Format &&
                !(header.Source == ReplaySource.Quaver && meta.Format is ChartFormat.OsuMania or ChartFormat.Etterna))
                continue;
            if (header.Source == ReplaySource.Neko &&
                !SongHistory.Identity(chart).Equals(header.ChartKey, StringComparison.OrdinalIgnoreCase)) continue;
            if (header.Source == ReplaySource.Yokko && found >= 0 &&
                charts[found].Metadata.DifficultyIndex != meta.DifficultyIndex)
                return -1; // A file digest alone cannot identify a block of a multi-chart simfile.
            if (found < 0 || index == selected) found = index;
        }
        return found;
    }

    public static bool Fits(ReplayHeader header, ChartMetadata meta)
    {
        if (header.Source == ReplaySource.Beatoraja)
        {
            var layout = meta.Bms();
            return (header.Keys == null || header.Keys == layout.Keys) &&
                header.RequiredLanes <= (layout.Keys == 9 ? 9 : layout.Keys + layout.Sides * 2);
        }
        int lanes = meta.LaneCount;
        if (header.Source == ReplaySource.Neko && meta.HasScratch && header.Keys != lanes)
            lanes = meta.Bms(true).Lanes;
        return (header.Keys == null || header.Keys == lanes) && header.RequiredLanes <= lanes;
    }
}
