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

    // Beat-based charts can put a note exactly on a fractional jump. Preserve
    // which side of it to draw, without changing integer judgement/replay times.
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
    public double ScrollStartMs => (double)StartMs + headFraction;
    public double ScrollEndMs => IsHold ? (double)EndMs + tailFraction : ScrollStartMs;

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
