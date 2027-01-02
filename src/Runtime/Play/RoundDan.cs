using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Shared by the HUD and the result sheet. Use the full transformed chart even
// when practice or a replay only visits part of its time axis.
public sealed record RoundDan(DanEstimate Map, ReadOnlyMemory<byte> Density, int EndMs)
{
    public static bool Supported(PlayChart chart) =>
        (chart.Bms == default ? chart.Keys : chart.Bms.Keys) is 4 or 7 && chart.Count >= 8;

    public static DanEstimate Estimate(PlayChart chart, ManiaModSet mods, IDanEstimator? estimator,
        MsdCalculator? calculator, ChartDifficulty? rating, CancellationToken token)
    {
        if (!Supported(chart)) return default;
        if (estimator != null)
        {
            try { return estimator.Estimate(chart, mods, token); }
            finally { estimator.ReleaseResources(); }
        }
        var (rows, pattern) = ChartDifficulty.AnalyzePattern(chart, mods, token, calculator);
        return DanEstimate.Estimate(pattern, rows, chart, mods, rating, token);
    }
}
