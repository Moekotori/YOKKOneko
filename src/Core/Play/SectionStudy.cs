using System.Numerics;
using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// Physical columns stay separate even when the rating model assigns a thumb.
// All traces share one time axis, so switching metrics never moves a selection.
public sealed class SectionTrace(int bins, bool middle = false)
{
    public float[] Left { get; } = new float[bins];
    public float[] Middle { get; } = middle ? new float[bins] : [];
    public float[] Right { get; } = new float[bins];

    internal float[] ForLane(int lane, int keys) =>
        lane < keys / 2 ? Left : keys == 7 && lane == 3 ? Middle : Right;
}

public sealed class SectionStudy
{
    private const int Limit = 4096;
    public int Keys { get; }
    public int OriginMs { get; }
    public int EndMs { get; }
    public int Bins { get; }
    public double StepMs { get; }
    public double Rate { get; }
    public bool Unscaled { get; }
    public SectionTrace Heads { get; }
    public SectionTrace Chords { get; }
    public SectionTrace Repeats { get; }
    public SectionTrace Held { get; }
    public SectionTrace Releases { get; }
    public SectionPressure? Pressure { get; }

    private SectionStudy(PlayChart chart, PatternRows rows, ManiaModSet mods, PressureCalculator? calculator,
        CancellationToken token)
    {
        Keys = rows.Keys;
        Unscaled = mods.HasDynamicRate;
        Rate = Unscaled ? 1 : mods.PlaybackRate;
        OriginMs = rows.FirstHeadMs;
        EndMs = Math.Max(chart.EndMs + 1, OriginMs + 1);
        StepMs = Math.Max(500 * Rate, (EndMs - OriginMs) / (double)Limit);
        Bins = Math.Clamp((int)Math.Ceiling((EndMs - OriginMs) / StepMs), 1, Limit);
        Heads = new(Bins, Keys == 7);
        Chords = new(Bins, Keys == 7);
        Repeats = new(Bins, Keys == 7);
        Held = new(Bins, Keys == 7);
        Releases = new(Bins, Keys == 7);
        MeasureHeads(rows, token);
        MeasureHolds(chart, token);
        token.ThrowIfCancellationRequested();
        if (!Unscaled && StepMs == 500 * Rate && calculator?.Invoke(rows, token) is { Length: > 0 } raw &&
            raw.Length % SectionPressure.Stride == 0)
            Pressure = new(raw, Bins);
    }

    public static SectionStudy Build(PlayChart chart, ManiaModSet mods, PressureCalculator? calculator = null,
        CancellationToken token = default)
    {
        // The source chart already has its arrangement, LN and scratch mods.
        // Use unscaled chart time for changing rates whose future clock is unknown.
        var fixedMods = mods.HasDynamicRate ? ManiaModSet.Empty : mods;
        var rows = ChartDifficulty.Analyze(chart, fixedMods, token, StarAlgorithm.Neko).Rows;
        if (rows.Keys is not (4 or 7) || rows.Rows.IsEmpty) throw new InvalidDataException("issue.chart.keys");
        return new(chart, rows, mods, calculator, token);
    }

    private int Bin(double ms) => Math.Clamp((int)((ms - OriginMs) / StepMs + 1e-9), 0, Bins - 1);

    private void MeasureHeads(PatternRows rows, CancellationToken token)
    {
        float frequency = (float)(1000 * Rate / StepMs);
        Span<double> last = stackalloc double[Keys];
        last.Fill(double.NegativeInfinity);
        int n = 0;
        foreach (ref readonly var row in rows.Rows)
        {
            if ((n++ & 511) == 0) token.ThrowIfCancellationRequested();
            double ms = Math.Round(row.Seconds * 1000d);
            int bin = Bin(OriginMs + ms);
            bool chord = BitOperations.PopCount(row.Mask) > 1;
            for (uint bits = row.Mask; bits != 0; bits &= bits - 1)
            {
                int lane = BitOperations.TrailingZeroCount(bits);
                Heads.ForLane(lane, Keys)[bin] += frequency;
                if (chord) Chords.ForLane(lane, Keys)[bin] += frequency;
                if (ms - last[lane] <= 230 * Rate + 1e-4) Repeats.ForLane(lane, Keys)[bin] += frequency;
                last[lane] = ms;
            }
        }
    }

    private void MeasureHolds(PlayChart chart, CancellationToken token)
    {
        float frequency = (float)(1000 * Rate / StepMs);
        int n = 0;
        for (int key = 0; key < Keys; key++)
        {
            int lane = key + (chart.Bms.Manual ? chart.Bms.FirstKey : 0);
            int lastEnd = OriginMs;
            var held = Held.ForLane(key, Keys);
            var releases = Releases.ForLane(key, Keys);
            foreach (ref readonly var note in chart.Lane(lane))
            {
                if ((n++ & 511) == 0) token.ThrowIfCancellationRequested();
                if (note.Kind == NoteKind.Mine) continue;
                if (note.Kind == NoteKind.Lift || note.IsHold) releases[Bin(note.EndMs)] += frequency;
                if (!note.IsHold) continue;
                // A key occupied by overlapping holds still occupies just one finger.
                int start = Math.Max(note.StartMs, lastEnd);
                if (start >= note.EndMs) continue;
                lastEnd = note.EndMs;
                int end = Bin(lastEnd);
                for (int b = Bin(start); b <= end; b++)
                {
                    double from = OriginMs + b * StepMs, to = from + StepMs;
                    held[b] += (float)(Math.Max(0, Math.Min(lastEnd, to) - Math.Max(start, from)) / StepMs);
                }
            }
        }
    }
}
