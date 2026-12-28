using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// One signed axis for both the rail and its marks. Project only the timing
// geometry: a combined LN grade or a broken hold must never move an input.
public readonly struct HitErrorScale(JudgementRules rules)
{
    private readonly double limit = Math.Max(rules.EarlyMiss, rules.LateTimeout);
    public int Bands { get; } = rules.Windows.Count;

    public double Boundary(int band, bool early)
    {
        var window = rules.Windows[band];
        return (early ? -window.Early : window.Late) / limit;
    }

    public double Position(in HitTiming hit)
    {
        double error = hit.ErrorMs;
        if (hit.DynamicLimitMs > 0) return Math.Clamp(error / hit.DynamicLimitMs, -1, 1);
        if (hit.Edge == TimingEdge.Tail)
            error = Project(error, hit.Scratch ? rules.ScratchRelease : rules.Release);
        else if (hit.Scratch)
            error = Project(error, rules.ScratchWindows);
        return Math.Clamp(error / limit, -1, 1);
    }

    // Release and scratch windows do not always differ by a constant factor.
    // Preserve the fractional distance within each early or late band.
    private double Project(double error, in HitWindows source)
    {
        if (error == 0 || source == rules.Windows) return error;
        double distance = Math.Abs(error);
        double from = 0, to = 0;
        for (int i = 0; i < source.Count; i++)
        {
            double edge = source[i].Side(error), target = rules.Windows[i].Side(error);
            // A zero-width source band (5KEY long scratch GOOD) owns no
            // offsets. Keep the exact edge in GREAT, then jump to the BAD band.
            if (edge == from) { to = target; continue; }
            if (edge < from) continue;
            if (distance == edge) return Math.CopySign(target, error);
            if (distance < edge)
                return Math.CopySign(to + (distance - from) * (target - to) / (edge - from), error);
            (from, to) = (edge, target);
        }
        return from > 0 ? error * (to / from) : error;
    }
}
