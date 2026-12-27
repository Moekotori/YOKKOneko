using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

// The result sheet and in-game comparison must target the same PB. A replay
// missing from the best row must not silently turn the runner-up into a PB.
public static class PersonalBest
{
    public static LocalScore? Find(IReadOnlyList<LocalScore> rows, string mods, string rules, int? layout)
    {
        LocalScore? best = null;
        foreach (var row in rows)
        {
            if (row.Fingerprint != mods || row.JudgementFingerprint != rules ||
                layout.HasValue && row.Keys != layout) continue;
            if (best == null || row.Score > best.Score ||
                row.Score == best.Score && best.ReplayId == null && row.ReplayId != null) best = row;
        }
        return best;
    }

    public static LocalScore? Latest(IReadOnlyList<LocalScore> rows, string mods, string rules, int layout)
    {
        LocalScore? latest = null;
        foreach (var row in rows)
        {
            if (row.Fingerprint == mods && row.JudgementFingerprint == rules && row.Keys == layout &&
                (latest == null || row.Played >= latest.Played)) latest = row;
        }
        return latest;
    }

    // Called only after applying the current layout and Mods. The stored header
    // is checked again before its edges can be used on those transformed lanes.
    public static ScoreTimeline? Load(LocalScore best, ReplayStore store, IndexedChart entry,
        PlayChart chart, ManiaModSet mods, JudgementProfile profile, CancellationToken token)
    {
        if (best.ReplayId == null || mods.IsAutomation) return null;
        token.ThrowIfCancellationRequested();
        var rules = new JudgementRules(profile, chart.OverallDifficulty, mods, chart.ChargeNotes);
        if (best.Fingerprint != mods.Fingerprint || best.JudgementFingerprint != rules.Fingerprint ||
            best.Keys != chart.Keys) return null;
        var (replay, _) = store.Open(best.ReplayId, SongHistory.Identity(entry), entry.Metadata.Format, chart.Keys);
        if (!replay.Mods.Equals(mods) || replay.Profile != profile || !replay.LaneMap.IsEmpty) return null;
        return new ReplayStudy(chart, replay).Race(best.Score, token);
    }
}
