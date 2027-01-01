using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// The chart already has the recorded lane order and Mods. Each run owns a
// fresh judge. No audio, score writes, or second mutable copy of live settings.
public sealed class ReplayStudy
{
    private readonly PlayChart chart;
    private readonly ManiaModSet mods;
    private readonly ReadOnlyMemory<PlayInput> recording;
    private readonly PlayReplay? replay;
    private readonly double origin;
    public JudgementProfile Original { get; }
    public bool CanJudgeTails => chart.HasLongNotes && !mods.Contains(ManiaModId.NoRelease);
    public double OverallDifficulty => mods.EffectiveOverallDifficulty(chart.OverallDifficulty);

    private ReplayStudy(PlayChart chart, ManiaModSet mods, JudgementProfile original)
    {
        this.chart = chart;
        this.mods = mods;
        Original = original;
    }

    public ReplayStudy(PlayChart chart, PlayReplay replay) : this(chart, replay, replay.Mods, replay.Profile) { }

    private ReplayStudy(PlayChart chart, PlayReplay replay, ManiaModSet active, JudgementProfile profile)
        : this(chart, active, profile)
    {
        replay.ValidateKeys(chart.Keys);
        this.replay = replay;
        origin = replay.OriginOffset(chart.ReplayOffsetMs);
    }

    public static ReplayStudy? Capture(PlaySession stopped)
    {
        if (stopped.Replay is { } replay) return new(stopped.Chart, replay);
        return stopped.Recording is { Overflowed: false } take && stopped.CanReview
            ? new ReplayStudy(stopped.Chart, stopped.Mods, stopped.Profile, take.Snapshot()) : null;
    }

    private ReplayStudy(PlayChart chart, ManiaModSet mods, JudgementProfile original, ReadOnlyMemory<PlayInput> take)
        : this(chart, mods, original) => recording = take;

    public JudgementProfile Select(JudgeStyle style, JudgementSource source, bool tails)
    {
        var profile = style == Original.Style ? Original : JudgementConversion.Match(style, source.Effective(mods));
        return profile with { JudgeTails = profile.SupportsTailToggle && (CanJudgeTails ? tails : Original.JudgeTails),
            MinesEnabled = Original.MinesEnabled };
    }

    // A guest competes on the player's scoring scale. The input and original
    // recording stay untouched. Lane order and rate are checked before simulation.
    public static ScoreTimeline? Guest(PlayChart chart, PlayReplay replay, ManiaModSet active,
        JudgementProfile profile, CancellationToken token = default)
    {
        if (replay.StoppedAtMs != null || active.IsAutomation || active.HasDynamicRate || replay.Mods.HasDynamicRate ||
            Math.Abs(active.PlaybackRate - replay.Mods.PlaybackRate) > .00001 ||
            !ManiaBeatmapModTransformer.SameArrangement(chart, active, replay) ||
            replay.Inputs.IsEmpty || replay.Keys.HasValue && replay.Keys != chart.Keys) return null;
        var study = new ReplayStudy(chart, replay, active, profile);
        return study.Race(null, token);
    }

    public ScoreTimeline? Race(int? expectedScore, CancellationToken token = default)
    {
        var history = new ScoreTimeline();
        var judge = Evaluate(Original, 0, token, history.Append);
        return Matches(judge, expectedScore) ? history : null;
    }

    public MissMap.Section[]? Mistakes(int expectedScore, CancellationToken token)
    {
        var misses = new MissMap(chart.EndMs);
        var judge = Run(Original, 0, token, null, null, misses);
        return Matches(judge, expectedScore) ? misses.Sections() : null;
    }

    private static bool Matches(Judgement judge, int? expectedScore) =>
        (expectedScore == null || judge.Score == expectedScore) && judge.Result.Count == judge.Total &&
        judge.Health.Failed == Failure.None;

    internal static ReplayOffsets IndexOffsets(PlayChart chart, PlayReplay replay, JudgementProfile profile,
        CancellationToken token)
    {
        var timings = new HitTimings(chart);
        new ReplayStudy(chart, replay, replay.Mods, profile).Run(profile, 0, token, null, timings);
        return new(timings.Offsets!);
    }

    // Positive adjustment delays the judgement line. Local recordings already
    // contain the old offset, so only subtract the requested difference.
    public Judgement Evaluate(JudgementProfile profile, int adjustmentMs, CancellationToken token = default,
        Action<double, int>? timeline = null) => Run(profile, adjustmentMs, token, timeline, null);

    private Judgement Run(JudgementProfile profile, int adjustmentMs, CancellationToken token,
        Action<double, int>? timeline, HitTimings? timings, MissMap? misses = null)
    {
        token.ThrowIfCancellationRequested();
        var judge = new Judgement(chart, mods, profile, replay?.StableClock(chart.ReplayOffsetMs, adjustmentMs) ?? default)
        {
            ContinueAfterFailure = replay?.StoppedAtMs == null,
            ScoreChanged = timeline,
            Timings = timings,
            Misses = misses,
            Analysis = timeline == null && timings == null && misses == null ? new(chart.StartMs, chart.EndMs) : null
        };
        var events = replay == null ? recording.Span : replay.Inputs;
        for (int i = 0; i < events.Length; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            var input = events[i];
            double at = input.TimeMs + origin - adjustmentMs;
            if (replay?.StoppedAtMs is double limit && at > limit) break;
            if (input.RegripCode != 0)
            {
                judge.Advance(at);
                judge.Resume(input.RegripCode - 1);
            }
            else judge.Apply(input with { TimeMs = at });
        }
        token.ThrowIfCancellationRequested();
        if (replay?.StoppedAtMs is double stop)
        {
            judge.Advance(Math.Max(judge.TimeMs, stop));
            return judge;
        }
        // All outstanding heads and tails must reach their own deadlines.
        var rules = judge.Rules;
        double last = Math.Max(Math.Max(rules.MaxTimeout, rules.ScratchTimeout),
            Math.Max(rules.Release.Late, Math.Max(rules.ScratchRelease.Late, rules.Mine.Late)));
        judge.Advance(Math.Max(judge.TimeMs, chart.EndMs + last + 1));
        return judge;
    }
}
