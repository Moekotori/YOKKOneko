using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

// Load one local take on the study worker. The stored judgement applies even
// if the player changed presets later. A stale take cannot hide chart data.
public static class SectionHistory
{
    public static MissMap.Section[]? Latest(SongHistory history, ReplayStore store, IndexedChart entry,
        PlayChart chart, ManiaModSet mods, CancellationToken token)
    {
        if (mods.HasDynamicRate || mods.IsAutomation) return null;
        string key = SongHistory.Identity(entry), fingerprint = mods.Fingerprint;
        LocalScore? latest = null;
        foreach (var row in history.Snapshot(key))
        {
            token.ThrowIfCancellationRequested();
            if (row.Keys == chart.Keys && row.Fingerprint == fingerprint && row.ReplayId != null &&
                (latest == null || row.Played >= latest.Played)) latest = row;
        }
        if (latest?.ReplayId == null) return null;
        try
        {
            token.ThrowIfCancellationRequested();
            var (replay, _) = store.Open(latest.ReplayId, key, entry.Metadata.Format, chart.Keys);
            if (!replay.Mods.Equals(mods) || !replay.LaneMap.IsEmpty) return null;
            return new ReplayStudy(chart, replay).Mistakes(latest.Score, token);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            return null;
        }
    }
}
