namespace YokkoNeko.Core.Play;

// One sample per successful physical head (including lifts). Miss deadlines, roll pulses,
// held tails and coincident stacked heads must not skew a calibration suggestion.
public sealed class RoundAnalysis(int firstMs, int lastMs)
{
    public Dans.DanSongScores? DanSongs { get; init; }
    private readonly int[] offsets = new int[1001];
    public PerformanceTimeline Timeline { get; } = new(firstMs, lastMs);
    private LaneAnalysis[] lanes = [];
    public ReadOnlySpan<LaneAnalysis> Lanes => lanes;
    public HoldAnalysis Holds { get; } = new();

    internal void Bind(PlayChart chart)
    {
        lanes = new LaneAnalysis[chart.Keys];
        for (int i = 0; i < lanes.Length; i++) lanes[i] = new() { Scratch = chart.Bms.IsScratch(i) };
        Holds.Spans = chart.HoldSpans;
    }

    private double sum, squares;
    public int Hits { get; private set; }
    public int Early { get; private set; }
    public int Late { get; private set; }
    public double MeanMs => sum / Math.Max(1, Hits);
    public double SpreadMs => Math.Sqrt(Math.Max(0, squares / Math.Max(1, Hits) - MeanMs * MeanMs));
    public double UnstableRate => TimingDistribution.RateFromSpread(SpreadMs);

    internal void Head(in Note note, double error)
    {
        lanes[note.Lane].Timing.Sample(error);
        if (note.Kind == NoteKind.Normal && note.IsHold) Holds.Press.Sample(error);
        int ms = Math.Clamp((int)Math.Round(error), -500, 500);
        offsets[500 + ms]++;
        Hits++;
        if (ms < 0) Early++;
        if (ms > 0) Late++;
        sum += error;
        squares += error * error;
    }

    internal void Record(in Note note, Grade grade, bool tail, bool mistake)
    {
        lanes[note.Lane].Record(grade, mistake);
        Holds.Record(note, tail, mistake);
    }

    public int MedianMs
    {
        get
        {
            if (Hits == 0) return 0;
            int count = 0, left = -1;
            for (int i = 0; i < offsets.Length; i++)
            {
                count += offsets[i];
                if (left < 0 && count > (Hits - 1) / 2) left = i;
                if (count > Hits / 2) return (int)Math.Round((left + i) / 2d - 500);
            }
            return 0;
        }
    }

    // Use the original 1 ms buckets, before the display histogram folds its tails.
    // The smallest symmetric window containing at least 90% uses nearest rank.
    public (int Within10Ms, int Within20Ms, int Radius90Ms) Precision()
    {
        int center = offsets.Length / 2;
        int count = offsets[center], ten = 0, twenty = 0;
        int target = Hits - Hits / 10;
        int radius = count >= target ? 0 : -1;
        for (int ms = 1; ms <= center; ms++)
        {
            count += offsets[center - ms] + offsets[center + ms];
            if (ms == 10) ten = count;
            if (ms == 20) twenty = count;
            if (radius < 0 && count >= target) radius = ms;
            if (ms >= 20 && radius >= 0) break;
        }
        return (ten, twenty, radius);
    }

    public int[] Histogram()
    {
        var bins = new int[41];
        for (int i = 0; i < offsets.Length; i++)
            bins[Math.Clamp((int)Math.Round((i - 500) / 5d) + 20, 0, 40)] += offsets[i];
        return bins;
    }

    public double[] Curve() => Timeline.AccuracyCurve();
}
