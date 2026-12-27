using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

public sealed record DanChallenge(string Name, DanRules Rules, ManiaModSet Mods, DanSong[] Songs,
    int PassedOthers = 0, bool Prerequisite = true, int Track = 0, bool PreviouslyPassed = false);

// One per manual attempt. Per-song counters consume the same resolved grades
// as the normal score. Input arrival time and render frames never choose a song.
public sealed class DanAttempt(DanChallenge challenge)
{
    public DanChallenge Challenge => challenge;
    private readonly Result[] scores = new Result[challenge.Songs.Length];
    public ReadOnlySpan<Result> Scores => scores;
    public bool Disqualified { get; private set; }

    public int SongAt(double timeMs)
    {
        int low = 0, high = scores.Length;
        while (low + 1 < high)
        {
            int mid = (low + high) / 2;
            if (challenge.Songs[mid].StartMs <= timeMs) low = mid;
            else high = mid;
        }
        return low;
    }

    // Keep the upcoming song on screen after the rest, including its lead-in.
    public int DisplayAt(double timeMs)
    {
        int song = SongAt(timeMs);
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

    internal void Record(int ms, Grade grade, JudgementRules rules, double error, bool mine)
    {
        int index = SongAt(ms);
        scores[index] = scores[index].Add(grade, rules, error, mine);
    }

    internal void DropHold(double at)
    {
        int index = SongAt(at);
        scores[index] = scores[index].DropHold();
    }

    public DanVerdict Verdict(Judgement judge)
    {
        if (judge.Failed) return DanVerdict.Failed;
        if (Disqualified) return DanVerdict.Paused;
        if (judge.Result.Count != judge.Total || judge.Result.Judged == 0) return DanVerdict.Incomplete;
        return challenge.Rules.Evaluate(judge.Result.Accuracy, challenge.Prerequisite);
    }

    public bool Passed(Judgement judge) =>
        Verdict(judge) is DanVerdict.Clear or DanVerdict.Overclear or DanVerdict.Master or DanVerdict.Halo;
}
