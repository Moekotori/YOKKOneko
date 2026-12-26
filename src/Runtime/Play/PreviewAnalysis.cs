using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public delegate float[]? MsdCalculator(PatternRows input, CancellationToken token);

public sealed record PreviewAnalysis(ChartPreview Preview, ChartDifficulty Difficulty, ChartPattern Pattern, int EndMs)
{
    public static PreviewAnalysis Build(PlayChart chart, ManiaModSet mods, double durationMs,
        MsdCalculator? calculator, CancellationToken token, StarAlgorithm algorithm = StarAlgorithm.Sunny,
        ChartDifficulty? known = null)
    {
        token.ThrowIfCancellationRequested();
        var transformed = ManiaBeatmapModTransformer.Apply(chart, mods);
        var preview = ChartPreview.Build(transformed, durationMs > 0 ? durationMs : transformed.EndMs, token);
        // A catalog hit already has the expensive Rebirth value. We still need
        // the row stream for pattern analysis and the same playback clock.
        var (difficulty, rows) = ChartDifficulty.Analyze(transformed, mods, token,
            known.HasValue ? StarAlgorithm.Neko : algorithm);
        token.ThrowIfCancellationRequested();
        var pattern = ChartPattern.Estimate(rows, calculator?.Invoke(rows, token));
        return new(preview, known ?? difficulty, pattern, transformed.EndMs);
    }
}
