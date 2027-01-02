using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

public readonly record struct LaneFrame(int First, int HeldEnd, bool Down, bool Holding,
    double PressMs, double HitMs, LaneVisibility Visibility, Grade HitGrade)
{
    public bool Sustaining { get; init; }
    public double? HoldBreakMs { get; init; }
    public bool MissedHoldHead { get; init; }
    public (float Opacity, double AgeMs) HoldGlow { get; init; }
    public bool Roll { get; init; }
    public TimingEdge HitEdge { get; init; }
    public double HitAgeMs { get; init; }
    public double PressAgeMs { get; init; }
    public double FlashAgeMs { get; init; }
    public Grade FlashGrade { get; init; }
    public double ReleaseAgeMs { get; init; }
}

// Reused until the next explicit request from the view. Input wakeups never write
// here. Scroll projection and published storyboard evaluation belong to the reader.
public sealed class PlayFrame
{
    private readonly LaneFrame[] lanes = new LaneFrame[PlayChart.MaxLanes];
    private readonly HitTiming[] timings = new HitTiming[HitTimings.Capacity];
    public int TimingCount { get; private set; }
    public ReadOnlySpan<HitTiming> RecentTimings => timings.AsSpan(0, Math.Min(TimingCount, timings.Length));
    private int pressesSinceFrame, lit;
    public PlayChart Chart { get; }
    public ManiaModSet Mods { get; }
    public JudgementRules Rules { get; }
    public ScrollView Scroll { get; }
    internal ScrollClock Motion { get; } = new();
    public double ScrollTimeAt(long timestamp) => Motion.At(timestamp, DisplayTimeMs);
    public StoryboardPlayer? Storyboard { get; }
    public bool HasRecordedInput { get; }
    public bool AcceptsLaneInput { get; }
    public bool Finished { get; private set; }
    public bool Failed { get; private set; }
    public double JudgementTimeMs { get; private set; }
    public double PositionMs { get; private set; }
    // Positive = current song, negative = upcoming song in a course break.
    public int DanStage { get; private set; }
    public double DisplayTimeMs { get; private set; }
    public double CountdownMs { get; private set; }
    private readonly bool introAllowed;
    public double IntroSkipMs => introAllowed && !Finished
        ? new PlayIntro(Chart, Rate).SkipWindowMs(JudgementTimeMs) : 0;
    public double CountdownDurationMs { get; }
    public int RegripMask { get; }
    public double Rate { get; private set; }
    public Result Result { get; private set; }
    public PlayKeyHistory Keys { get; } = new();
    public TimingWindow Window { get; } = new();
    public TrainingTarget Target { get; }
    public double Margin => MaximumAccuracy - Target.Accuracy;
    public PracticeStats Practice { get; private set; }
    private readonly double[] trend = new double[5];
    public ReadOnlyMemory<double> Trend { get; private set; }
    public RoundDan? DanMeter { get; }
    public UInt128 MissMarkers { get; private set; }
    public int TotalObjects { get; }
    public TrainingCurve? Curve { get; }
    public PracticeRange? Range { get; }
    public bool Replay { get; }
    public int FurthestHeadMs { get; private set; } = int.MinValue;
    public double UnstableRate { get; private set; }
    public double Stars { get; }
    public int Score { get; private set; }
    // Spectators and rivals keep using the common score. Local counters may exceed Int32.
    public long DisplayScore { get; private set; }
    public double MaximumAccuracy { get; private set; } = 1;
    public ReplayPresses? Presses { get; }
    public ReplayOffsets? Offsets { get; }
    public int Pills { get; private set; } = -1;
    public int CoolStreak { get; private set; }
    public int JamCombo { get; private set; }
    public int JamPoints { get; private set; }
    public bool ShowHealth { get; }
    public double Health { get; private set; }
    public int Lives { get; private set; }
    public string LastName { get; private set; } = "";
    public Grade LastGrade { get; private set; }
    public double LastHitMs { get; private set; }
    public TimingSample Timing { get; internal set; }
    public ref readonly LaneFrame Lane(int lane) => ref lanes[lane];

    public ReadOnlySpan<int> VisibleNotes(int lane)
    {
        ref readonly var state = ref lanes[lane];
        bool keepHead = Rules.Family == JudgeFamily.Osu && Rules.TimedRelease &&
            state.Sustaining && !state.Roll && !state.HoldBreakMs.HasValue && state.HeldEnd == state.First + 1;
        return Scroll.VisibleNotes(lane, state.First, state.HeldEnd, keepHead);
    }

    // Both field renderers consume the same per-note grip, independent of
    // receptor lights, which can already reflect a newer keyboard event.
    public NotePlacement ProjectNote(int lane, int index, out bool active, out double? brokenAt)
    {
        ref readonly var state = ref lanes[lane];
        bool covered = index < state.HeldEnd || state.Visibility.HeldAhead(index);
        active = covered && state.Sustaining;
        brokenAt = null;
        if (!covered || Rules.Family != JudgeFamily.Osu) return Scroll.Project(lane, index, covered);
        ref readonly var note = ref Chart.Lane(lane)[index];
        if (note.Kind != NoteKind.Normal || !note.IsHold) return Scroll.Project(lane, index, true);
        brokenAt = state.HoldBreakMs;
        if (state.MissedHoldHead) return Scroll.Project(lane, index, false);
        // Position the break on the same visual clock used to draw the body.
        // Its fade still starts at the input event on the judgement clock.
        return Scroll.ProjectHeldSpan(lane, index, brokenAt - displayDelayMs);
    }

    // A down/up pair between draws gets one lit receptor without extending
    // the actual key state, hold judgement or recorded input.
    public bool ReceptorLit(int lane) => (lit & (1 << lane)) != 0;

    // A late release clears a held light, but a new tap must survive this draw.
    internal void LatchReceptors(int down, int presses)
    {
        pressesSinceFrame |= presses;
        lit = down | pressesSinceFrame;
    }

    internal PlayFrame(PlaySession play)
    {
        Chart = play.Chart;
        Target = TrainingTarget.Resolve(play);
        DanMeter = play.DanMeter;
        TotalObjects = play.Judge.Total;
        Curve = play.Curve;
        Range = play.Plan.Practice;
        Replay = play.Replay != null;
        if (!play.HasRecordedInput) CopyTrend(play.Run);
        Stars = play.Difficulty.Stars;
        introAllowed = play.IntroAllowed;
        CountdownDurationMs = play.ResumeLeadMs > 0 ? play.ResumeLeadMs : play.CountdownMs;
        RegripMask = play.ResumeLeadMs > 0 ? play.RegripMask : 0;
        Mods = play.Mods;
        Rules = play.Judge.Rules;
        Scroll = play.Scroll;
        Storyboard = play.Storyboard;
        HasRecordedInput = play.HasRecordedInput;
        AcceptsLaneInput = play.AcceptsLaneInput;
        Presses = play.ReplayPresses;
        Offsets = play.ReplayOffsets;
        ShowHealth = play.Judge.Health.Enabled;
    }

    private int displayDelayMs;

    private void CopyTrend(PracticeRun run)
    {
        run.Trend.CopyTo(trend);
        Trend = trend.AsMemory(0, run.Trend.Length);
    }

    internal void Publish(PlaySession play, int newPresses = 0, bool nextFrame = true)
    {
        // A touch or controller command can publish again before the same draw.
        if (nextFrame) pressesSinceFrame = 0;
        pressesSinceFrame |= newPresses;
        lit = pressesSinceFrame;
        var judge = play.Judge;
        if (judge.Timings is { } history && TimingCount != history.Total)
        {
            history.CopyRecent(timings);
            TimingCount = history.Total;
            Window.Update(RecentTimings);
            UnstableRate = history.UnstableRate;
        }
        if (Result != judge.Result)
        {
            FurthestHeadMs = judge.FurthestHeadMs;
            Score = judge.Score;
            MaximumAccuracy = judge.MaximumAccuracy;
        }
        MissMarkers = judge.Misses?.Markers ?? 0;
        DisplayScore = judge.O2?.Score ?? Score;
        Result = judge.Result;
        if (!Finished && play.Finished && !HasRecordedInput) CopyTrend(play.Run);
        Finished = play.Finished;
        Failed = judge.Failed;
        JudgementTimeMs = judge.TimeMs;
        PositionMs = play.PositionMs;
        DanStage = play.Dan?.DisplayAt(JudgementTimeMs) ?? 0;
        Keys.Publish(play.Keys, JudgementTimeMs, Chart.Keys);
        if (!HasRecordedInput) Practice = play.PracticeStats;
        DisplayTimeMs = play.DisplayTimeMs;
        displayDelayMs = play.Plan.DisplayDelayMs;
        CountdownMs = play.CountdownMs;
        Rate = play.Rate;
        Health = judge.Health.Value;
        Pills = judge.O2 is { Enabled: true } o2 ? o2.Pills : -1;
        CoolStreak = judge.O2?.Streak ?? 0;
        JamCombo = judge.O2?.JamCombo ?? 0;
        JamPoints = judge.O2?.JamPoints ?? 0;
        Lives = judge.Health.Lives;
        LastName = judge.LastName;
        LastGrade = judge.LastGrade;
        LastHitMs = judge.LastHitMs;
        for (int lane = 0; lane < Chart.Keys; lane++)
        {
            bool down = play.IsDown(lane);
            if (down) lit |= 1 << lane;
            ref readonly var feedback = ref play.Feedback[lane];
            bool holding = judge.Holding(lane);
            bool roll = holding && judge.Rolling(lane);
            lanes[lane] = new(Chart.Lane(lane).Length - judge.Remaining(lane).Length, judge.HeldEndIndex(lane),
                down, holding, feedback.PressMs, feedback.HitMs, judge.Visibility(lane), feedback.Grade)
            {
                Roll = roll,
                HoldBreakMs = feedback.Hold.DetachedAt(judge.HoldBreakMs(lane)),
                HoldGlow = feedback.Hold.Glow(Keys.NowMs),
                MissedHoldHead = judge.MissedHoldHead(lane),
                Sustaining = CountdownMs > 0 && !HasRecordedInput && holding && !roll
                    ? down : judge.Sustaining(lane),
                HitEdge = feedback.Edge,
                HitAgeMs = Keys.NowMs - feedback.HitAt,
                PressAgeMs = Keys.NowMs - feedback.PressAt,
                FlashAgeMs = Keys.NowMs - feedback.FlashAt,
                FlashGrade = feedback.FlashGrade,
                ReleaseAgeMs = Keys.NowMs - feedback.ReleaseAt
            };
        }
        Storyboard?.Publish();
    }
}
