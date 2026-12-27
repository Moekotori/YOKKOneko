using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// LNMODE 3 integrates signed held time between input edges. Store the next
// threshold, so changing the frame rate cannot change the gauge or fail time.
internal sealed class BmsChargeGauge(int keys)
{
    private const double IntervalMs = 200;
    private readonly Charge[] lanes = new Charge[keys];

    private struct Charge
    {
        public int Start, End;
        public double Next;
        public bool Held, Covered;
    }

    public void Begin(in Note note, double at, bool down)
    {
        lanes[note.Lane] = new Charge
        {
            Start = note.StartMs, End = note.EndMs,
            Next = Math.Max(at, note.StartMs) + IntervalMs, Held = down
        };
    }

    public void Grip(int lane, double at, bool down, bool covered = false)
    {
        ref var charge = ref lanes[lane];
        if (charge.Covered || charge.End == 0 || at >= charge.End) return;
        charge.Covered = covered;
        if (charge.Held == down) return;
        // Reverse progress, e.g. +50 ms takes 250 ms to reach -200 ms.
        charge.Next = 2 * (Math.Max(at, charge.Start) + IntervalMs) - charge.Next;
        charge.Held = down;
    }

    public void Advance(double through, ManiaHealthState health, PerformanceTimeline? timeline, double accuracy)
    {
        while (health.Failed == Failure.None)
        {
            int first = -1;
            for (int i = 0; i < lanes.Length; i++)
            {
                ref readonly var charge = ref lanes[i];
                if (charge.Next < charge.End && charge.Next <= through &&
                    (first < 0 || charge.Next < lanes[first].Next)) first = i;
            }
            if (first < 0) return;
            health.ChargeTick(lanes[first].Held);
            timeline?.Point(lanes[first].Next, accuracy, health.Value);
            lanes[first].Next += IntervalMs;
        }
    }
}
