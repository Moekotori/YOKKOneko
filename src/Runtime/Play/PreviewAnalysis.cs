using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public sealed record PreviewAnalysis(ChartPreview Preview, ChartDifficulty Difficulty, ChartPattern Pattern,
    DanEstimate Dan, int EndMs)
{
    public ChartProgress? Progress { get; init; }
    public PreviewScroll? Scroll { get; init; }

    public static PreviewAnalysis Build(PlayChart chart, ManiaModSet mods, double durationMs,
        MsdCalculator? calculator, CancellationToken token, StarAlgorithm algorithm = StarAlgorithm.Sunny,
        ChartDifficulty? known = null)
    {
        token.ThrowIfCancellationRequested();
        return FromPlayable(ManiaBeatmapModTransformer.Apply(chart, mods), mods, durationMs, calculator,
            token, algorithm, known);
    }

    public static PreviewAnalysis FromPlayable(PlayChart transformed, ManiaModSet mods, double durationMs,
        MsdCalculator? calculator, CancellationToken token, StarAlgorithm algorithm, ChartDifficulty? known,
        (PatternRows Rows, ChartPattern Pattern)? measured = null)
    {
        // Plain lanes can be searched directly. Nested notes and scroll groups
        // need the shared visibility index even when CS is enabled.
        bool projected = transformed.Timing != ChartTiming.Default || transformed.HasStacks;
        var preview = ChartPreview.Build(transformed, durationMs > 0 ? durationMs : transformed.EndMs,
            token, includeTimes: !projected);
        // A catalog hit already has the expensive Rebirth value. We still need
        // the row stream for pattern analysis and the same playback clock.
        var (difficulty, rows, pattern) = measured is { } capture && known is { } current
            ? (current, capture.Rows, capture.Pattern)
            : ChartDifficulty.Analyze(transformed, mods, token, known.HasValue ? StarAlgorithm.Neko : algorithm, calculator);
        token.ThrowIfCancellationRequested();
        var rating = known ?? difficulty;
        var dan = DanEstimate.Estimate(pattern, rows, transformed, mods, rating, token);
        var progress = ChartProgress.Build(transformed, mods, durationMs, token);
        token.ThrowIfCancellationRequested();
        return new(preview, rating, pattern, dan, transformed.EndMs)
        {
            Progress = progress,
            Scroll = projected ? new PreviewScroll(transformed, mods.Contains(ManiaModId.ConstantSpeed)) : null
        };
    }
}
