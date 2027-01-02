using System;
using System.Threading;
using System.Threading.Tasks;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Prepare alongside startup. In-round retries keep the same opponents.
// A new attempt after results includes the most recent saved play.
internal sealed class ScoreRace : IDisposable
{
    private readonly CancellationTokenSource cancel = new();
    private readonly Task<RivalBoard>? preparation;
    internal RivalBoard? Ready => preparation is { IsCompletedSuccessfully: true } ? preparation.Result : null;

    internal static string Notice(RivalIssue issue) => issue switch
    {
        RivalIssue.Health => "race.health",
        RivalIssue.Rate => "race.rate",
        RivalIssue.Arrangement => "race.arrangement",
        RivalIssue.Chart => "race.chart",
        RivalIssue.Incomplete => "race.incomplete",
        RivalIssue.Unreadable => "race.unreadable",
        RivalIssue.Failed => "race.failed",
        _ => ""
    };

    public ScoreRace(PlaySession session, IndexedChart chart, SongHistory scores, ReplayStore traces)
    {
        if (!session.CanRecord) return;
        var group = RaceEntries.Select(scores, chart, session.Chart, session.Mods, session.Profile);
        if (group.Best?.ReplayId == null && group.Last?.ReplayId == null && group.Guest == null) return;
        var token = cancel.Token;
        var active = session.Chart;
        var mods = session.Mods;
        var profile = session.Profile;
        preparation = Task.Run(() => group.Load(traces, chart, active, mods, profile, token), token);
    }

    public void Dispose()
    {
        cancel.Cancel();
        cancel.Dispose();
    }
}
