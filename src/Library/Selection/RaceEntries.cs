using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

// Capture only the selected rows while the song history belongs to the UI
// thread. A stale or unreadable recording must not invalidate the other slots.
public sealed record RaceEntries(LocalScore? Best, LocalScore? Last, string? Guest)
{
    public static RaceEntries Select(SongHistory scores, IndexedChart entry, PlayChart chart,
        ManiaModSet mods, JudgementProfile profile)
    {
        var rows = scores.For(SongHistory.Identity(entry));
        var rules = new JudgementRules(profile, chart.OverallDifficulty, mods, chart.ChargeNotes);
        string timing = rules.Fingerprint, config = mods.Fingerprint;
        return new(PersonalBest.Find(rows, config, timing, entry.Metadata.HasScratch ? chart.Keys : null),
            PersonalBest.Latest(rows, config, timing, chart.Keys), scores.RaceReplay(entry));
    }

    public RivalBoard Load(ReplayStore store, IndexedChart entry, PlayChart chart, ManiaModSet mods,
        JudgementProfile profile, CancellationToken token)
    {
        var rivals = new List<ScoreRival>(3);
        bool shared = Best?.ReplayId != null && Last?.ReplayId == Best.ReplayId;
        Local(Best, shared ? RivalKind.BestAndLast : RivalKind.Best);
        if (!shared) Local(Last, RivalKind.Last);
        var issue = Guest == null ? RivalIssue.None : RivalIssue.Unreadable;
        if (Guest != null && ReplayReader.Supports(Guest))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                // Re-match the file against this one chart, even if a different
                // replay has replaced the file since the shelf scan.
                var (_, replay) = ReplayFiles.Open(Guest, [entry], 0, token);
                var result = ReplayStudy.Guest(chart, replay, mods, profile, token);
                issue = result.Issue;
                if (result.Timeline is { } line) rivals.Add(new(RivalKind.Guest, line, replay.Player));
            }
            catch (InvalidDataException e) when (e.Message is "issue.replay.chart" or "issue.replay.keys")
            {
                issue = e.Message == "issue.replay.chart" ? RivalIssue.Chart : RivalIssue.Arrangement;
            }
            catch (Exception e) when (e is not (OutOfMemoryException or OperationCanceledException)) { }
        }
        token.ThrowIfCancellationRequested();
        return new(rivals, issue);

        void Local(LocalScore? row, RivalKind kind)
        {
            token.ThrowIfCancellationRequested();
            if (row?.ReplayId == null) return;
            try
            {
                if (PersonalBest.Load(row, store, entry, chart, mods, profile, token) is { } line)
                    rivals.Add(new(kind, line));
            }
            catch (Exception e) when (e is not (OutOfMemoryException or OperationCanceledException)) { }
        }
    }
}
