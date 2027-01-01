using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Absolute song milliseconds, independent of scroll speed and the device's playback rate.
// Projected charts already have indexed notes. Only pack time pairs for the
// simple constant-speed view, without duplicating a projected chart in Godot.
public sealed record ChartPreview(int[][] Lanes, byte[] Density)
{
    public static ChartPreview Build(PlayChart chart, double durationMs, CancellationToken token = default,
        bool includeTimes = true)
    {
        int[][] lanes = includeTimes ? new int[chart.Keys][] : [];
        const int buckets = 176;
        Span<int> hits = stackalloc int[buckets];
        hits.Clear();
        int highest = 1;
        for (int i = 0; i < chart.Keys; i++)
        {
            token.ThrowIfCancellationRequested();
            var notes = chart.Lane(i);
            int[]? times = null;
            if (includeTimes) lanes[i] = times = new int[2 * notes.Length];
            for (int j = 0; j < notes.Length; j++)
            {
                if ((j & 1023) == 0) token.ThrowIfCancellationRequested();
                ref readonly var note = ref notes[j];
                if (times != null)
                {
                    times[2 * j] = note.StartMs;
                    times[2 * j + 1] = note.EndMs;
                }
                int bucket = (int)(note.StartMs * (double)buckets / Math.Max(1, durationMs));
                if ((uint)bucket < buckets) highest = Math.Max(highest, ++hits[bucket]);
            }
        }
        var density = new byte[buckets];
        for (int i = 0; i < buckets; i++)
            density[i] = (byte)Math.Round(100 * Math.Sqrt((double)hits[i] / highest));
        return new(lanes, density);
    }
}
