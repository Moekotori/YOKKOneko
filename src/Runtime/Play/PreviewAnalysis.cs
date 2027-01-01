using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public sealed record PreviewAnalysis(ChartPreview Preview, ChartDifficulty Difficulty, ChartPattern Pattern,
    DanEstimate Dan, int EndMs)
{
    public ChartProgress? Progress { get; init; }
    public PreviewScroll? Scroll { get; init; }
    public Func<CancellationToken, DanEstimate>? ResolveDan { get; init; }

    public static PreviewAnalysis Build(PlayChart chart, ManiaModSet mods, double durationMs,
        MsdCalculator? calculator, CancellationToken token, StarAlgorithm algorithm = StarAlgorithm.Sunny,
        ChartDifficulty? known = null, IDanEstimator? estimator = null)
    {
        token.ThrowIfCancellationRequested();
        return FromPlayable(ManiaBeatmapModTransformer.Apply(chart, mods), mods, durationMs, calculator,
            token, algorithm, known, estimator: estimator);
    }

    public static PreviewAnalysis FromPlayable(PlayChart transformed, ManiaModSet mods, double durationMs,
        MsdCalculator? calculator, CancellationToken token, StarAlgorithm algorithm, ChartDifficulty? known,
        (PatternRows Rows, ChartPattern Pattern)? measured = null, IDanEstimator? estimator = null)
    {
        // Plain lanes can be searched directly. Nested notes and scroll groups
        // need the shared visibility index even when CS is enabled.
        bool projected = transformed.Timing != ChartTiming.Default || transformed.HasStacks;
        var preview = ChartPreview.Build(transformed, durationMs > 0 ? durationMs : transformed.EndMs,
            token, includeTimes: !projected);
        ChartDifficulty rating;
        PatternRows rows;
        ChartPattern pattern;
        if (known is { } current)
        {
            rating = current;
            (rows, pattern) = measured ?? ChartDifficulty.AnalyzePattern(transformed, mods, token, calculator);
        }
        else
            (rating, rows, pattern) = ChartDifficulty.Analyze(transformed, mods, token, algorithm, calculator);
        token.ThrowIfCancellationRequested();
        var dan = estimator == null ? DanEstimate.Estimate(pattern, rows, transformed, mods, rating, token) : default;
        var progress = ChartProgress.Build(transformed, mods, durationMs, token);
        token.ThrowIfCancellationRequested();
        return new(preview, rating, pattern, dan, transformed.EndMs)
        {
            Progress = progress,
            ResolveDan = estimator != null && rows.Keys is 4 or 7 && rows.Rows.Length >= 8
                ? ct => estimator.Estimate(transformed, mods, ct) : null,
            Scroll = projected ? new PreviewScroll(transformed, mods.Contains(ManiaModId.ConstantSpeed)) : null
        };
    }
}
