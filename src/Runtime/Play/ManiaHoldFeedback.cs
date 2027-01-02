using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Follow accepted grip changes even when several edges land between draws.
// A re-grip before the head can restore its motion without undoing a scored drop.
internal struct ManiaHoldFeedback
{
    private double? firstBreak, detached;
    private bool lit;
    private double transition, started;
    private float level;

    public readonly double? DetachedAt(double? scoredBreak) =>
        scoredBreak == firstBreak ? detached : scoredBreak;

    public void Observe(Judgement judge, int lane, double playbackMs, bool seeking = false)
    {
        double? broken = judge.HoldBreakMs(lane);
        if (broken != firstBreak) firstBreak = detached = broken;
        bool held = judge.Sustaining(lane);
        if (broken.HasValue && !judge.MissedHoldHead(lane) && judge.Holding(lane))
        {
            int start = judge.Remaining(lane)[0].StartMs;
            if (held && judge.TimeMs <= start) detached = null;
            else if (!held) detached ??= judge.TimeMs;
        }
        if (held == lit) return;
        level = seeking ? 0 : Opacity(playbackMs);
        transition = playbackMs;
        if (held) started = playbackMs;
        lit = held;
    }

    private readonly float Opacity(double now)
    {
        float elapsed = (float)Math.Max(0, now - transition);
        return lit ? level + (1 - level) * Math.Min(1, elapsed / 80)
            : level * Math.Max(0, 1 - elapsed / 120);
    }

    public readonly (float Opacity, double AgeMs) Glow(double now) =>
        (Opacity(now), Math.Max(0, now - started));
}
