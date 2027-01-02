using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// One bounded profile shared by the seek strip and the practice selector.
// Horizontal coordinates are chart milliseconds. Density is events per
// second of playback. A speed ramp uses the rate at each bin's centre.
public sealed record ChartProgress(double DurationMs, float[] Press, float[] Release,
    float[] LowSpeed, float[] HighSpeed)
{
    public bool IncludesZoom { get; init; }
    // Instantaneous position changes have no finite velocity. Count them
    // separately so opposite jumps in one bin cannot cancel each other.
    public int[] JumpCounts { get; init; } = [];
    public double[] FirstJumpMs { get; init; } = [];
    // Subset of Press: heads that share their exact timestamp with another key.
    public float[] ChordPress { get; init; } = [];
    public float[] Bpm { get; init; } = [];
    public ChartBreak[] Rests { get; init; } = [];

    public static ChartProgress Build(PlayChart chart, ManiaModSet mods, double audioMs, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        double duration = Math.Max(1, Math.Max(chart.EndMs, audioMs));
        int count = (int)Math.Clamp(Math.Round(duration / (1000 * mods.PlaybackRate)), 1, 512);
        double width = duration / count;
        var press = new float[count];
        var release = new float[count];
        var chords = new float[count];
        var rests = new PracticeRests(chart.Breaks);
        var bpm = chart.Timing == ChartTiming.Default ? [] : new float[count];
        int Bin(double ms) => Math.Clamp((int)(ms / width), 0, count - 1);

        // Merge the already ordered lanes without allocating a second note list.
        Span<int> cursor = stackalloc int[chart.Keys];
        cursor.Clear();
        int at = chart.StartMs, scanned = 0;
        while (at != int.MaxValue)
        {
            int next = int.MaxValue, heads = 0, keys = 0;
            for (int lane = 0; lane < chart.Keys; lane++)
            {
                var notes = chart.Lane(lane);
                ref int i = ref cursor[lane];
                int before = heads;
                while (i < notes.Length && notes[i].StartMs == at)
                {
                    if ((scanned++ & 511) == 0) token.ThrowIfCancellationRequested();
                    ref readonly var note = ref notes[i++];
                    if (note.Kind == NoteKind.Mine) continue;
                    rests.Observe(at, note.EndMs);
                    if (note.Kind != NoteKind.Lift) heads++;
                    if (note.Kind == NoteKind.Lift || note.IsHold) release[Bin(note.EndMs)]++;
                }
                if (heads != before) keys++;
                if (i < notes.Length) next = Math.Min(next, notes[i].StartMs);
            }
            int bin = Bin(at);
            press[bin] += heads;
            if (keys > 1) chords[bin] += heads;
            at = next;
        }
        for (int i = 0; i < count; i++)
        {
            double mid = (i + .5) * width;
            double rate = mods.PlaybackRateAt(mid, chart.StartMs, chart.EndMs);
            float scale = (float)(1000 * rate / width);
            press[i] *= scale;
            release[i] *= scale;
            chords[i] *= scale;
            if (bpm.Length != 0) bpm[i] = (float)(60000 * rate / chart.Timing.PeriodAt(mid));
        }

        var profile = new ChartProgress(duration, press, release, [], [])
            { ChordPress = chords, Bpm = bpm, Rests = rests.Finish() };
        if (mods.Contains(ManiaModId.ConstantSpeed)) return profile;
        float[] low = new float[count], high = new float[count];
        Array.Fill(low, float.PositiveInfinity);
        Array.Fill(high, float.NegativeInfinity);
        bool variable = false, zoomed = false;
        int[]? jumps = null;
        double[]? firstJump = null;
        int steps = 0;
        foreach (var section in chart.ScrollProfile.Sections())
        {
            if ((steps++ & 511) == 0) token.ThrowIfCancellationRequested();
            variable |= section.Modified;
            zoomed |= section.Zoomed;
            if (section.JumpAtEnd != 0)
            {
                int i = Bin(section.End);
                jumps ??= new int[count];
                firstJump ??= new double[count];
                if (jumps[i]++ == 0 || section.End < firstJump[i]) firstJump[i] = section.End;
            }
            int last = Bin(Math.BitDecrement(section.End));
            // Include both sides of jumps, even for a sub-millisecond reversal.
            // Sample each linear ramp at the bin edges, not just its midpoint.
            for (int b = Bin(section.Start); b <= last; b++)
            {
                float a = Finite(section.SpeedAt(b == 0 ? section.Start : b * width));
                float z = Finite(section.SpeedAt((b + 1) * width));
                low[b] = Math.Min(low[b], Math.Min(a, z));
                high[b] = Math.Max(high[b], Math.Max(a, z));
            }
        }
        if (!variable) return profile;
        for (int b = 0; b < count; b++)
            if (low[b] > high[b]) low[b] = high[b] = 1;
        return profile with
        {
            LowSpeed = low, HighSpeed = high, IncludesZoom = zoomed,
            JumpCounts = jumps ?? [], FirstJumpMs = firstJump ?? []
        };

        static float Finite(double speed) => (float)Math.Clamp(speed, -float.MaxValue, float.MaxValue);
    }
}
