using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public enum CurveMode { Pressure, Hands, Density, Repeats, Holds }

// One full-song time axis, including intro and breaks. Bin maxima retain
// short bursts when a long song must fit in a small HUD or browser source.
public sealed class TrainingCurve
{
    public const int Width = 112;
    private readonly byte[][] values = new byte[5][];
    public int EndMs { get; }
    public bool HasPressure { get; }
    public bool HasSections { get; }
    public ReadOnlyMemory<byte> Right { get; }
    public ReadOnlyMemory<byte> Misses { get; }
    public ReadOnlyMemory<byte> Values(CurveMode mode) => values[(int)Effective(mode)];

    public CurveMode Effective(CurveMode mode) => !HasSections || mode == CurveMode.Pressure && !HasPressure
        ? CurveMode.Density : mode;

    public TrainingCurve(int endMs, ReadOnlySpan<byte> density, SectionStudy? study, MissMap.Section[]? misses)
    {
        EndMs = Math.Max(1, endMs);
        HasSections = study != null;
        HasPressure = study?.Pressure != null;
        int Bin(double ms) => Math.Clamp((int)(ms * Width / EndMs), 0, Width - 1);
        var marks = new byte[Width];
        if (misses != null)
            foreach (var section in misses)
                marks.AsSpan(Bin(section.FirstMs), Bin(section.LastMs) - Bin(section.FirstMs) + 1).Fill(1);
        Misses = marks;
        if (study == null)
        {
            var fallback = values[(int)CurveMode.Density] = new byte[Width];
            for (int i = 0; i < density.Length; i++)
            {
                int bin = i * Width / density.Length;
                fallback[bin] = Math.Max(fallback[bin], density[i]);
            }
            return;
        }

        var pressure = study.Pressure?.Axes[0];
        var right = new byte[Width];
        Right = right;
        void Reduce(CurveMode mode, SectionTrace trace)
        {
            bool pair = mode == CurveMode.Hands;
            var output = values[(int)mode] = new byte[Width];
            Span<float> first = stackalloc float[Width], second = stackalloc float[Width];
            first.Clear();
            second.Clear();
            float peak = 0;
            for (int i = 0; i < study.Bins; i++)
            {
                float l = trace.Left[i], r = trace.Right[i];
                float mid = trace.Middle.Length == 0 ? 0 : trace.Middle[i];
                float height = mode == CurveMode.Pressure ? Math.Max(l, r) : pair ? l : l + mid + r;
                int start = Bin(study.OriginMs + i * study.StepMs);
                int end = Bin(study.OriginMs + (i + 1) * study.StepMs - .001);
                for (int j = start; j <= end; j++)
                {
                    first[j] = Math.Max(height, first[j]);
                    if (pair) second[j] = Math.Max(r, second[j]);
                }
                peak = Math.Max(peak, pair ? Math.Max(l, r) : height);
            }
            if (peak <= 0) return;
            for (int i = 0; i < Width; i++)
            {
                output[i] = (byte)Math.Round(100 * first[i] / peak);
                if (pair) right[i] = (byte)Math.Round(100 * second[i] / peak);
            }
        }
        if (pressure != null) Reduce(CurveMode.Pressure, pressure);
        Reduce(CurveMode.Hands, pressure ?? study.Heads);
        Reduce(CurveMode.Density, study.Heads);
        Reduce(CurveMode.Repeats, study.Repeats);
        Reduce(CurveMode.Holds, study.Held);
    }

    internal static TrainingCurve Build(PlayChart chart, ManiaModSet mods, ReadOnlyMemory<byte> density,
        PressureCalculator? pressure, Func<PlayChart, MissMap.Section[]?>? history, CancellationToken token)
    {
        try
        {
            var study = chart.Keys is 4 or 7 ? SectionStudy.Build(chart, mods, pressure, token) : null;
            return new(chart.EndMs, density.Span, study, history?.Invoke(chart));
        }
        catch (Exception e) when (e is not (OperationCanceledException or OutOfMemoryException))
        {
            // Optional analysis must not prevent the round from opening.
            return new(chart.EndMs, density.Span, null, null);
        }
    }
}
