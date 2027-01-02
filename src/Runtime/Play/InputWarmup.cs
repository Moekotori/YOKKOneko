using System.Runtime.CompilerServices;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Runtime.Play;

// Run each style's first JIT compilation during chart preparation. This tiny,
// isolated judge has no audio output, recorder, or reference to the live round.
internal static class InputWarmup
{
    private static int prepared;

    private static class State<T> { internal static int Ready; }

    public static bool First<T>() =>
        RuntimeFeature.IsDynamicCodeCompiled && Interlocked.Exchange(ref State<T>.Ready, 1) == 0;

    // Typed method groups keep the targets verifiable at build time. Do not
    // invoke them on the live session, play a dummy sound or retain delegates.
    // The prepared input and sample methods use AggressiveOptimization so
    // their small field accessors are inlined before the first real strike.
    public static void Compile(params Delegate[] methods)
    {
        foreach (var method in methods)
            RuntimeHelpers.PrepareMethod(method.Method.MethodHandle);
    }

    public static void PrepareSkin(IPreparedAudioSamplePlayback output)
    {
        // Exercise the skin selection code with no handles bound. This bank
        // cannot enqueue audio or disturb the live samples.
        if (First<SkinSoundBank>()) new SkinSoundBank(output, false).Hit(default, default);
    }

    public static void Prepare(JudgementProfile profile)
    {
        if (!RuntimeFeature.IsDynamicCodeCompiled) return;
        int bit = 1 << (int)profile.Style;
        if ((Interlocked.Or(ref prepared, bit) & bit) != 0) return;
        var chart = new PlayChart(4, [new(0, 0, 0), new(1, 50, 160)]);
        var judge = new Judgement(chart, profile: profile) { Analysis = new(0, 160), Timings = new(chart) };
        var strike = new PlayInput(-1, 0, true);
        judge.Apply(strike);
        if (First<LaneFeedback>())
        {
            var feedback = new LaneFeedback();
            feedback.Reset();
            feedback.Record(strike, new PlayKeyHistory(), judge.Timings, 0, judge);
            feedback.Repeat(0, 0, 0);
        }
        judge.Apply(new(1, 0, false));
        judge.Apply(new(51, 1, true));
        judge.Apply(new(160, 1, false));
        _ = judge.Score;
        _ = judge.MaximumAccuracy;
        _ = judge.Timings.UnstableRate;
        Span<HitTiming> hits = stackalloc HitTiming[4];
        judge.Timings.CopyRecent(hits);
        var axis = new HitErrorScale(judge.Rules);
        foreach (ref readonly var hit in hits[..Math.Min(hits.Length, judge.Timings.Total)])
            _ = axis.Position(hit);
        if (First<SampleCapture>())
        {
            _ = chart.Timing.SamplePointAt(0);
            Compile(default(SampleCapture).Trigger);
        }
    }
}
