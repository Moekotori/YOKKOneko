namespace YokkoNeko.Core.Play;

// Each half second contains left/right pairs in PatternSkill order, starting
// with the highest local pressure. These values never enter stored MSD or SSR.
public delegate float[]? PressureCalculator(PatternRows input, CancellationToken token);

public sealed class SectionPressure
{
    public const int Stride = 16;
    public SectionTrace[] Axes { get; }

    internal SectionPressure(float[] values, int bins)
    {
        Axes = new SectionTrace[Stride / 2];
        for (int axis = 0; axis < Axes.Length; axis++)
        {
            var series = Axes[axis] = new(bins);
            int available = Math.Min(bins, values.Length / Stride);
            for (int i = 0; i < available; i++)
            {
                int at = i * Stride + axis * 2;
                series.Left[i] = values[at];
                series.Right[i] = values[at + 1];
            }
            if (axis != (int)PatternSkill.Stamina) continue;
            // Sustained demand, averaged over up to eight seconds behind each
            // cursor. The native input is the stamina base, not a player's skill.
            Smooth(series.Left);
            Smooth(series.Right);
        }
    }

    private static void Smooth(float[] values)
    {
        const int length = 16;
        Span<float> previous = stackalloc float[length];
        previous.Clear();
        double sum = 0;
        for (int i = 0; i < values.Length; i++)
        {
            ref float old = ref previous[i % length];
            sum += (double)values[i] - old;
            old = values[i];
            values[i] = (float)Math.Max(0, sum / Math.Min(length, i + 1));
        }
    }
}
