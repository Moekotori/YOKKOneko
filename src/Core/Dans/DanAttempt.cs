using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

public sealed record DanChallenge(string Name, DanRules Rules, ManiaModSet Mods, DanSong[] Songs,
    int PassedOthers = 0, bool Prerequisite = true, int Track = 0, bool PreviouslyPassed = false,
    BmsCourseRun? Run = null);

// Only a manual challenge can receive a verdict.
public sealed class DanAttempt(DanChallenge challenge)
{
    public DanChallenge Challenge => challenge;
    public DanSongScores Breakdown { get; } = new(challenge.Songs);
    public ReadOnlySpan<Result> Scores => Breakdown.Scores;
    public bool Disqualified { get; private set; }

    public bool StageCleared(Judgement judge) => !Disqualified && !judge.Failed &&
        judge.Result.Count == judge.Total && judge.Result.Judged > 0 && judge.Health.Value > 0;

    // Keep the upcoming song on screen after the rest, including its lead-in.
    public int DisplayAt(double timeMs)
    {
        int song = Breakdown.SongAt(timeMs);
        var rest = challenge.Songs[song].Rest;
        if (rest.EndMs <= rest.StartMs || timeMs < rest.StartMs) return song + 1;
        return timeMs < rest.EndMs ? -(song + 2) : song + 2;
    }

    public void Pause(double timeMs)
    {
        if (challenge.Rules.Pause == DanPause.Anytime ||
            challenge.Rules.Pause == DanPause.BetweenSongs && DisplayAt(timeMs) < 0) return;
        Disqualified = true;
    }

    public DanVerdict Verdict(Judgement judge)
    {
        if (judge.Failed) return DanVerdict.Failed;
        if (Disqualified) return DanVerdict.Paused;
        if (judge.Result.Count != judge.Total || judge.Result.Judged == 0) return DanVerdict.Incomplete;
        if (challenge.Rules.Sequential)
            return challenge.Run is { } run && run.Stage == run.Total && StageCleared(judge)
                ? DanVerdict.Clear : DanVerdict.Incomplete;
        return challenge.Rules.Evaluate(judge.Result.Accuracy, challenge.Prerequisite);
    }

    public bool Passed(Judgement judge) =>
        Verdict(judge) is DanVerdict.Clear or DanVerdict.Overclear or DanVerdict.Master or DanVerdict.Halo;
}
