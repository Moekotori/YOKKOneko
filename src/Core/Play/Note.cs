namespace YokkoNeko.Core.Play;

public enum NoteKind : byte { Normal, Roll, Lift, Mine }

public readonly record struct Note(int Lane, int StartMs, int EndMs)
{
    public byte BeatColor { get; init; }
    // BMS D/E values in half-percent units. Zero keeps the selected gauge's default damage.
    public byte MineDamage { get; init; }
    public HitSample Sample { get; init; }
    public NoteKind Kind { get; init; }
    public int ScrollGroup { get; init; }
    public bool IsHold => EndMs > StartMs;

    // Retain sub-millisecond chart timestamps for beat-grid rules and scroll jumps.
    // Neither includes a visual offset or a rendered coordinate.
    private readonly float headFraction, tailFraction;
    private readonly int start = StartMs, end = EndMs;
    public int StartMs
    {
        get => start;
        init { if (value != start) headFraction = 0; start = value; }
    }
    public int EndMs
    {
        get => end;
        init { if (value != end) tailFraction = 0; end = value; }
    }
    public double SourceStartMs => (double)StartMs + headFraction;
    public double SourceEndMs => IsHold ? (double)EndMs + tailFraction : SourceStartMs;
    public double ScrollStartMs => SourceStartMs;
    public double ScrollEndMs => SourceEndMs;

    public Note(int lane, int startMs, int endMs, double scrollStart, double scrollEnd)
        : this(lane, startMs, endMs)
    {
        headFraction = Fraction(scrollStart - startMs);
        tailFraction = Fraction(scrollEnd - endMs);
    }

    private static float Fraction(double value)
    {
        if (!(value is >= -.5 and <= .5)) throw new InvalidDataException("issue.chart.note_time");
        float result = (float)value;
        return result < value ? MathF.BitIncrement(result) : result;
    }
}
