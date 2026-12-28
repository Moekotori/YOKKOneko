using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

public readonly record struct BmsStageResult(DanSong Song, Result Result);

// Only the next stage of the same uninterrupted attempt inherits this checkpoint.
public sealed record BmsCourseRun(int Total, double Gauge, BmsStageResult[] Completed)
{
    public int Stage => Completed.Length + 1;

    public BmsCourseRun? Advance(DanAttempt attempt, Judgement judge)
    {
        if (attempt.Challenge.Run != this || Stage >= Total || !attempt.StageCleared(judge)) return null;
        return new(Total, judge.Health.Value, [.. Completed, new(attempt.Challenge.Songs[0], judge.Result)]);
    }
}
