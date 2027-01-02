using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Written by the round owner for both live and recorded input. Chart timestamps
// drive skin events. Playback timestamps keep the native pulse stable across rate changes.
internal sealed class LaneFeedback
{
    internal struct Lane
    {
        internal double PressMs, PressAt, ReleaseAt, HitMs, HitAt, FlashAt;
        internal Grade Grade, FlashGrade;
        internal TimingEdge Edge;
        internal ManiaHoldFeedback Hold;
    }

    private readonly Lane[] lanes = new Lane[PlayChart.MaxLanes];
    private int presses;
    internal ref readonly Lane this[int lane] => ref lanes[lane];

    internal void Reset()
    {
        presses = 0;
        Array.Fill(lanes, new Lane
        {
            PressMs = double.NegativeInfinity, ReleaseAt = double.NegativeInfinity,
            PressAt = double.NegativeInfinity, FlashAt = double.NegativeInfinity,
            HitMs = double.NegativeInfinity, HitAt = double.NegativeInfinity
        });
    }

    internal void ObserveHolds(Judgement judge, PlayKeyHistory keys, int count, bool seeking = false)
    {
        if (judge.Rules.Family != JudgeFamily.Osu) return;
        double now = keys.Time(judge.TimeMs);
        for (int i = 0; i < count; i++)
            lanes[i].Hold.Observe(judge, i, now, seeking);
    }

    internal void Record(in PlayInput input, PlayKeyHistory keys, HitTimings timings, int before, Judgement judge)
    {
        if (!keys.Record(input.TimeMs, input.Lane, input.Down)) return;
        double at = keys.Recent(0).TimeMs;
        ref var state = ref lanes[input.Lane];
        if (judge.Rules.Family == JudgeFamily.Osu)
            state.Hold.Observe(judge, input.Lane, at);
        if (input.Down)
        {
            presses |= 1 << input.Lane;
            state.PressMs = input.TimeMs;
            state.PressAt = at;
        }
        else state.ReleaseAt = at;
        if (timings.Total == before || !timings.TryGetHitSince(before, out var hit)) return;
        state.HitMs = hit.TimeMs;
        state.HitAt = at;
        state.Grade = hit.Grade;
        state.Edge = hit.Edge;
    }

    internal void Flash(int lane, Grade grade, double at)
    {
        lanes[lane].FlashAt = at;
        lanes[lane].FlashGrade = grade;
    }

    internal int TakePresses()
    {
        int mask = presses;
        presses = 0;
        return mask;
    }

    // Covered stack rows and roll ticks have no independent timing mark.
    internal void Repeat(int lane, double chartMs, double at)
    {
        ref var state = ref lanes[lane];
        if (!double.IsFinite(state.HitMs) || state.HitMs >= chartMs) return;
        state.HitMs = chartMs;
        state.HitAt = at;
        state.Edge = TimingEdge.Press;
    }
}
