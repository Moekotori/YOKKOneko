using Godot.Collections;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Bridge;

// Only called on a completed (or simulated) round. Never expose a mutable
// judge to the scene or push individual input events across the bridge.
internal static class PerformanceBreakdown
{
    internal static Dictionary Pack(RoundAnalysis analysis)
    {
        Array<Dictionary> lanes = [];
        foreach (var lane in analysis.Lanes)
        {
            var data = Timing(lane.Timing);
            data["scratch"] = lane.Scratch;
            data["judged"] = lane.Judgements;
            data["errors"] = lane.Mistakes;
            data["best"] = lane.BestRate * 100;
            data["error_rate"] = lane.ErrorRate * 100;
            lanes.Add(data);
        }
        var h = analysis.Holds;
        var precision = analysis.Precision();
        var history = analysis.Timeline;
        var samples = history.Samples(out int worstIndex);
        var times = new int[samples.Length];
        var life = new double[samples.Length];
        var accuracy = new double[samples.Length];
        for (int i = 0; i < samples.Length; i++)
            (times[i], life[i], accuracy[i]) = samples[i];
        return new()
        {
            ["within_10"] = precision.Within10Ms, ["within_20"] = precision.Within20Ms,
            ["radius_90"] = precision.Radius90Ms, ["ur"] = analysis.UnstableRate,
            ["lanes"] = lanes, ["press"] = Timing(h.Press), ["release"] = Timing(h.Release),
            ["missed_heads"] = h.MissedHeads, ["missed_tails"] = h.MissedTails,
            ["early_drops"] = h.EarlyDrops, ["regrips"] = h.Regrips,
            ["inside"] = h.InsideTaps, ["inside_errors"] = h.InsideErrors,
            ["times"] = times, ["life"] = life, ["accuracy"] = accuracy,
            ["worst"] = history.WorstMs, ["worst_index"] = worstIndex, ["loss"] = history.WorstLoss * 100
        };
    }

    private static Dictionary Timing(TimingDistribution timing) => new()
    {
        ["samples"] = timing.Count, ["mean"] = timing.MeanMs, ["ur"] = timing.UnstableRate,
        ["early"] = timing.Early, ["late"] = timing.Late
    };
}
