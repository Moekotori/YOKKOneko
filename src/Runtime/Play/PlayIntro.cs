using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// The remaining window and the seek destination share the same chart clock.
internal readonly record struct PlayIntro(PlayChart Chart, double Rate)
{
    internal static double ApproachStart(int firstNoteMs, double rate) => firstNoteMs - 2000 * rate;
    public double TargetMs => ApproachStart(Chart.StartMs, Rate);

    // Hide the action once skipping would save less than one real second.
    public double SkipWindowMs(double now) => Math.Max(0, (TargetMs - now) / Rate - 1000);

    public (double Start, double Lead) Opening(RoundPlan plan, bool skip)
    {
        double audioTarget = TargetMs + plan.OffsetMs;
        if (skip) return (audioTarget, Math.Max(0, -audioTarget) / Rate);

        // A later song has its own audio boundary. Never rewind into the previous
        // song for a short gap or for a storyboard that spans the whole course.
        if (plan.Practice is { UseSongIntro: true, StartMs: > 0 } song)
            return (song.StartMs, Math.Max(0, song.StartMs - audioTarget) / Rate);

        // The music's own intro counts towards the approach. Authored visuals
        // include display compensation, while samples are on the music clock.
        double earliest = Math.Min(audioTarget, Chart.StartMs + plan.OffsetMs - Chart.AudioLeadInMs);
        if (Chart.Storyboard is { FitToStage: false } board)
            earliest = Math.Min(earliest, board.Start + plan.OffsetMs + plan.DisplayDelayMs);
        if (Chart.Samples is { HasStoryboardCues: true, Cues.Length: > 0 } samples)
            earliest = Math.Min(earliest, samples.Cues[0].At);
        return (0, Math.Max(0, -earliest) / Rate);
    }
}
