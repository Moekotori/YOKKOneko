using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Physical spans are independent from the judge. Missed keys, redundant taps and
// re-grips are useful even when they receive no grade. Times are chart milliseconds.
public sealed class ReplayPresses
{
    public readonly record struct Span(double Down, double Up, int Group, bool Released);
    private readonly Span[][] lanes;

    public ReplayPresses(PlayChart chart, PlayReplay replay, double? stoppedAt = null)
    {
        double origin = replay.OriginOffset(chart.ReplayOffsetMs);
        int n = chart.Keys;
        var counts = new int[n];
        lanes = new Span[n][];
        var starts = new double[n];
        var pointers = new int[n];

        // Count exact spans to avoid growing a collection for every lane or
        // allocating a second full copy of a long recording during preparation.
        for (int pass = 0; pass < 2; pass++)
        {
            int held = 0;
            double last = stoppedAt ?? chart.EndMs;
            foreach (var e in replay.Inputs)
            {
                double at = e.TimeMs + origin;
                last = Math.Max(last, at);
                int bit = 1 << e.Lane;
                int next = e.RegripCode != 0 ? e.RegripCode - 1 : e.Down ? held | bit : held & ~bit;
                int diff = (held ^ next) & ((1 << n) - 1);
                for (; diff != 0; diff &= diff - 1)
                {
                    int lane = System.Numerics.BitOperations.TrailingZeroCount((uint)diff);
                    if ((next & (1 << lane)) != 0) starts[lane] = at;
                    else Append(lane, at, true, pass);
                }
                held = next;
            }
            for (int i = 0; i < n; i++)
            {
                if ((held & (1 << i)) != 0) Append(i, last, false, pass);
                if (pass == 0) lanes[i] = new Span[counts[i]];
            }
        }

        void Append(int lane, double end, bool released, int pass)
        {
            if (pass == 0) { counts[lane]++; return; }
            var notes = chart.Lane(lane);
            double start = starts[lane];
            int j = pointers[lane];
            // For grouped SV the nearest target head supplies the visual axis only.
            while (j + 1 < notes.Length && Math.Abs(notes[j + 1].StartMs - start) <= Math.Abs(notes[j].StartMs - start)) j++;
            pointers[lane] = j;
            lanes[lane][lanes[lane].Length - counts[lane]--] =
                new(start, end, notes.IsEmpty ? 0 : notes[j].ScrollGroup, released);
        }
    }

    public ReadOnlySpan<Span> Between(int lane, double first, double last)
    {
        var spans = lanes[lane];
        int lo = 0, hi = spans.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (spans[mid].Up < first) lo = mid + 1;
            else hi = mid;
        }
        int start = lo;
        hi = spans.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (spans[mid].Down <= last) lo = mid + 1;
            else hi = mid;
        }
        return spans.AsSpan(start, lo - start);
    }
}
