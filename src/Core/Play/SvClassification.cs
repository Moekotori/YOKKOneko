namespace YokkoNeko.Core.Play;

// A catalog tag describes how the difficulty reads as a whole. It must never
// remove short effects from the scroll track or decide CS score eligibility.
internal static class SvClassification
{
    private const int MinimumPercent = 7;
    private const double MaxPlateauMs = 3000;
    // Allow for float keyframes at exactly 0.9x or 1.1x.
    private static bool Differs(double speed, double reference = 1) => Math.Abs(speed - reference) >= .10 - 1e-6;

    public static bool Matches(ChartTiming timing, double[] ends, double first)
    {
        double last = ends.Max();
        // Include the first approach, not a long empty intro. A single row
        // has only its approach to inspect.
        double start = first == last ? Math.Min(0, first - 1) : Math.Clamp(0, first - 1000, first);
        double duration = last - start;
        double requiredMs = duration * MinimumPercent / 100;
        int requiredChanges = Math.Min(6, (int)Math.Ceiling(duration / 10_000));
        int requiredStrongChanges = (int)Math.Ceiling(duration / 3000);
        double? steadyGroupSpeed = null;
        for (int group = 0; group < ends.Length; group++)
        {
            if (ends[group] <= start) continue;
            double previous = 0, previousPeriod = 0, initialZoom = 1;
            double affectedMs = 0, specialMs = 0, dominant = 1, balance = 0;
            int independent = 0, strong = 0;
            foreach (var section in timing.Sections(group, start, ends[group]))
            {
                double speed = section.Velocity;
                double ms = section.End - section.Start;
                if (section.Start == start)
                {
                    // Simultaneous groups can move at different constant speeds.
                    if (ms >= requiredMs)
                    {
                        steadyGroupSpeed ??= speed;
                        if (Differs(speed, steadyGroupSpeed.Value)) return true;
                    }
                    dominant = previous = speed;
                    previousPeriod = timing.PeriodAt(start);
                    initialZoom = section.From;
                }
                // Duration-weighted majority vote. A constant multiplier such as
                // 1.5x is the normal speed for that chart, even with many controls.
                balance += Differs(speed, dominant) ? -ms : ms;
                if (balance < 0)
                {
                    dominant = speed;
                    balance = -balance;
                }
                // Accumulate small steps of a ramp, ignoring repeated sample controls.
                if (independent < requiredChanges && strong < requiredStrongChanges && Differs(speed, previous))
                {
                    // Distance per beat stays constant during ordinary BPM changes.
                    double period = timing.PeriodAt(section.Start);
                    if (Differs(speed, previous * previousPeriod / period)) independent++;
                    if (Math.Abs(speed - previous) >= .25) strong++;
                    previous = speed;
                    previousPeriod = period;
                }
                if (Differs(speed)) affectedMs += ms;

                // Stops, reversals and field zooms can disrupt reading even on
                // their own. A very short reverse can move notes a long way.
                specialMs += Math.Abs(section.JumpAtEnd);
                if (speed <= 0) specialMs += ms * (1 - speed);
                else if ((Differs(section.From) || Differs(section.To)) &&
                    (Differs(section.From, initialZoom) || Differs(section.To, initialZoom)))
                    specialMs += ms;
                if (specialMs >= 150) return true;
            }
            if (affectedMs < requiredMs) continue;
            // BPM tricks can act like SV, but a few tempo changes in a song cannot.
            if (independent < requiredChanges && strong < requiredStrongChanges) continue;
            if (HasCoverage(timing.Sections(group, start, ends[group]), dominant, requiredMs)) return true;
        }
        return false;
    }

    // Verify only candidates. Limit each steady stretch so one long tempo
    // shift and a few millisecond-long accents cannot supply all the coverage.
    private static bool HasCoverage(IEnumerable<ScrollSection> sections, double dominant, double requiredMs)
    {
        double plateau = dominant, remaining = 0;
        foreach (var section in sections)
        {
            double speed = section.Velocity;
            if (Differs(speed, plateau))
            {
                plateau = speed;
                remaining = MaxPlateauMs;
            }
            if (Math.Abs(speed - dominant) < .10 * Math.Max(1, dominant) - 1e-6) continue;
            double contribution = Math.Min(remaining, section.End - section.Start);
            remaining -= contribution;
            requiredMs -= contribution;
            if (requiredMs <= 0) return true;
        }
        return false;
    }
}
