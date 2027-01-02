using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

internal static class PlayEnding
{
    // Return chart time. Only the short feedback window is measured in real milliseconds.
    public static double At(PlayChart chart, int wholeEndMs, RoundPlan plan, bool cinema,
        double durationMs, double rate)
    {
        if (plan.Practice is { } practice) return Math.Min(practice.EndMs, wholeEndMs + 1000d);

        double audioEnd = durationMs - plan.OffsetMs;
        double lastCue = chart.Samples is { HasStoryboardCues: true, Cues.Length: > 0 } samples
            ? samples.Cues[^1].At - plan.OffsetMs : double.NegativeInfinity;
        if (cinema)
        {
            double visualEnd = (chart.Storyboard?.OutroEnd ?? 0) + plan.DisplayDelayMs;
            double outro = Math.Max(audioEnd, Math.Max(visualEnd, lastCue + 850));
            return Math.Max(chart.EndMs + 850, Math.Min(outro, audioEnd + 3000));
        }

        // A silent tail or a stray storyboard command must not hold the results screen.
        double end = Math.Clamp(audioEnd, chart.EndMs + 450 * rate, chart.EndMs + 900 * rate);
        if (lastCue > chart.EndMs && lastCue <= chart.EndMs + 1200 * rate)
            end = Math.Max(end, Math.Min(lastCue + 450 * rate, chart.EndMs + 1500 * rate));
        return end;
    }
}
