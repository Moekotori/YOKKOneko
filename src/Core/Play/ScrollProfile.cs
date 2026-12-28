using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// One continuous interval between velocity changes, zoom jumps or ramp endpoints.
// The scale at End is the incoming value, before any simultaneous jumps.
public readonly record struct ScrollSection(double Start, double End, double Velocity, double From, double To)
{
    public double JumpAtEnd { get; init; }
    public bool Zoomed => From != 1 || To != 1;
    public bool Modified => Velocity != 1 || Zoomed || JumpAtEnd != 0;
    // CS eligibility still accounts for isolated effects hidden by the catalog filter.
    public bool Significant => JumpAtEnd != 0 || OutsideBand(Velocity) || OutsideBand(From) || OutsideBand(To);
    private static bool OutsideBand(double value) => value is < .99 or > 1.01;

    // Local motion at the receptor. Farther away a zoom also moves the note itself.
    public double SpeedAt(double ms)
    {
        if (ms <= Start || From == To) return Velocity * From;
        if (ms >= End) return Velocity * To;
        return Velocity * (From + (To - From) * ((ms - Start) / (End - Start)));
    }
}

// Describe the original difficulty even after a lane transformation or CS.
// An unused group, or events after its last release, cannot move any notes.
public sealed class ScrollProfile
{
    private readonly ChartTiming timing;
    private readonly double[] ends;
    private readonly double first;

    internal ScrollProfile(ChartTiming timing, double[] ends, double first)
    {
        this.timing = timing;
        this.ends = ends;
        this.first = first;
    }

    public bool HasSv => SvClassification.Matches(timing, ends, first);

    public bool SuppressedBy(ManiaModSet mods, bool markedSv = false) =>
        mods.Contains(ManiaModId.ConstantSpeed) && (markedSv || Sections().Any(section => section.Significant));

    public IEnumerable<ScrollSection> Sections()
    {
        for (int group = 0; group < ends.Length; group++)
        {
            if (double.IsNegativeInfinity(ends[group])) continue;
            // A chart consisting of a single row at zero still has an approach.
            double from = Math.Min(Math.Min(0, first), ends[group] - 1);
            foreach (var section in timing.Sections(group, from, ends[group]))
                yield return section;
        }
    }
}
