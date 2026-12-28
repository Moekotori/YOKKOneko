using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

// Convert the beat grid to display distances independently of note judgement.
internal static class BeatScroll
{
    public static ScrollTrack Build(ReadOnlySpan<BeatTimeline.Part> parts, double origin, double offset,
        IEnumerable<ScrollFactor>? factors, double? referenceBpm)
    {
        double reference = referenceBpm is > 0 ? 60_000 / referenceBpm.Value : parts[0].Period;
        var changes = new List<ScrollChange>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            ref readonly var row = ref parts[i];
            double jump = row.Jump;
            if (i > 0 && parts[i - 1].Warped)
            {
                // The audio skipped these beats. They still occupy their full
                // signed space, including changes of SCROLLS inside the warp.
                ref readonly var previous = ref parts[i - 1];
                jump += (row.Beat - previous.Beat) * reference * previous.Scroll;
            }
            if (row.Before < row.After)
            {
                Add(row.Before, 0, jump);
                jump = 0;
            }
            Add(row.After, row.Scroll * reference / row.Period, jump);
        }
        // A pause on the very first beat must not freeze the entire lead-in.
        return new ScrollTrack(parts[0].Scroll * reference / parts[0].Period, changes, factors);

        void Add(double time, double velocity, double jump)
        {
            // Match the exact evaluation order used for notes and bars.
            double at = time - origin + offset;
            // Multiple skipped rows can share one instant. Intermediate offsets
            // never exist on screen and must not stretch a hold through them.
            if (changes.Count != 0 && changes[^1].At == at)
                changes[^1] = new(at, velocity) { Jump = changes[^1].Jump + jump };
            else changes.Add(new(at, velocity) { Jump = jump });
        }
    }
}
