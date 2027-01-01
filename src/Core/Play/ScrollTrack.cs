namespace YokkoNeko.Core.Play;

// Scroll velocity integrates into a position. A speed factor instead zooms the entire
// field at the current instant. Neither changes the timestamp of a judgement.
public readonly record struct ScrollChange(double At, double Velocity)
{
    // Signed distance in units of one millisecond at normal speed. Applied at At.
    public double Jump { get; init; }
}
public readonly record struct ScrollFactor(double At, double Scale, double DurationMs = 0)
{
    // Explicit ramp source, also the lead-in scale for the first factor.
    // Some formats restart at the previous target even if interrupted.
    public double? From { get; init; }
}
public readonly record struct ScrollBounds(double Min, double Max)
{
    public static ScrollBounds Between(double a, double b) => new(Math.Min(a, b), Math.Max(a, b));
}

// Quaver's track is measured in signed hundredths. With large jumps the marker
// can exceed 2^53. Subtract the integer positions *before* converting to pixels.
// Other chart formats retain their continuous coordinates.
internal readonly record struct ScrollPoint(double Linear, long Ticks = 0) : IComparable<ScrollPoint>
{
    public double Value => Linear + Ticks / 100d;
    public int CompareTo(ScrollPoint other) => Ticks == other.Ticks
        ? Linear.CompareTo(other.Linear) : Ticks.CompareTo(other.Ticks);

    public static double operator -(ScrollPoint a, ScrollPoint b)
    {
        if (a.Ticks == b.Ticks) return a.Linear - b.Linear;
        // Opposite signs cannot cancel, but subtracting them as longs could overflow.
        return ((a.Ticks ^ b.Ticks) < 0 ? (double)a.Ticks - b.Ticks : a.Ticks - b.Ticks) / 100d;
    }
}

internal readonly record struct ScrollExtent(ScrollPoint Min, ScrollPoint Max)
{
    public static ScrollExtent Between(ScrollPoint a, ScrollPoint b) => a.CompareTo(b) <= 0 ? new(a, b) : new(b, a);
    public ScrollExtent Include(ScrollExtent other) => new(Min.CompareTo(other.Min) < 0 ? Min : other.Min,
        Max.CompareTo(other.Max) > 0 ? Max : other.Max);
    public ScrollBounds Bounds => new(Min.Value, Max.Value);
}

public sealed class ScrollTrack
{
    private readonly record struct Segment(double At, ScrollPoint Position, double Velocity, bool Reverse,
        bool BeforeJump = false);
    private readonly record struct Extremes(int MinIndex, int MaxIndex);

    private readonly record struct Zoom(double At, double From, double To, double Duration)
    {
        public double AtTime(double ms, bool keyframes = false)
        {
            if (Duration <= 0 || ms >= At + Duration) return To;
            if (!keyframes) return From + (To - From) * ((ms - At) / Duration);
            // Quaver chooses the active interval in double time, then interpolates
            // in float time. Some adjacent keyframes are only one float apart.
            float fraction = ((float)ms - (float)At) / (float)Duration;
            float delta = (float)To - (float)From;
            // Finite, opposite extreme keyframes can overflow a float subtraction.
            return float.IsFinite(delta) ? (float)From + delta * fraction : From + (To - From) * fraction;
        }
    }

    private readonly Segment[] segments;
    private readonly Zoom[] zooms;
    private readonly double initialScale;
    private readonly bool quantized;
    private readonly Extremes[] extrema;
    internal bool NeedsIndex { get; }

    public ScrollTrack(double initial, IEnumerable<ScrollChange> changes, IEnumerable<ScrollFactor>? factors = null)
        : this(initial, changes, factors, false) { }

    // Quaver integrates each SV interval in hundredths of a track unit. Its SSF points
    // are absolute keyframes, unlike a duration-based transition to a target scale.
    public static ScrollTrack FromKeyframes(double initial, IEnumerable<ScrollChange> changes,
        IEnumerable<ScrollFactor> factors) => new(initial, changes, factors, true);

    private ScrollTrack(double initial, IEnumerable<ScrollChange> changes, IEnumerable<ScrollFactor>? factors,
        bool keyframes)
    {
        quantized = keyframes;
        var ordered = changes.OrderBy(v => v.At).ToArray();
        int jumps = ordered.Count(c => c.Jump != 0);
        if (keyframes && jumps != 0) throw new InvalidDataException("issue.chart.scroll");
        segments = new Segment[ordered.Length + jumps + 1];
        var last = segments[0] = new(0, default, CheckedSpeed(initial, quantized), initial < 0);
        NeedsIndex = initial <= 0 || keyframes || jumps != 0;
        bool turns = jumps != 0;
        int count = 0;
        for (int i = 0; i < ordered.Length; i++)
        {
            var (at, velocity) = ordered[i];
            CheckTime(at);
            NeedsIndex |= velocity <= 0;
            bool reverse = velocity == 0 ? last.Reverse : velocity < 0;
            turns |= reverse != last.Reverse;
            // A huge velocity over a fraction of a millisecond is a common way to
            // teleport a note. Validate the integrated distance, not the multiplier.
            ScrollPoint position;
            if (quantized)
            {
                float ticks = ((float)at - (float)last.At) * (float)last.Velocity * 100f;
                try { position = new(0, checked(last.Position.Ticks + (long)ticks)); }
                catch (OverflowException ex) { throw new InvalidDataException("issue.chart.distance", ex); }
            }
            else position = new(last.Position.Linear + (at - last.At) * last.Velocity);
            if (ordered[i].Jump is not 0 and var jump)
            {
                if (!double.IsFinite(jump) || Math.Abs(jump) > 1e12)
                    throw new InvalidDataException("issue.chart.distance");
                // Include both limits in folded holds. Binary search always lands
                // on the outgoing side, even when seeking exactly to the jump.
                segments[++count] = new(at, position, last.Velocity, last.Reverse, true);
                position = new(position.Linear + jump);
            }
            last = segments[++count] = new(at, position, CheckedSpeed(velocity, quantized), reverse);
        }
        // Dense Quaver maps can have 100k changes. Keep segment indices instead of
        // copying two positions into every node of the folded-hold range tree.
        extrema = turns ? new Extremes[2 * count] : [];
        if (turns)
        {
            for (int i = 0; i < count; i++)
                extrema[count + i] = new(i + 1, i + 1);
            for (int i = count - 1; i > 0; i--)
            {
                var (a, b) = extrema[2 * i];
                var (c, d) = extrema[2 * i + 1];
                extrema[i] = new(segments[a].Position.CompareTo(segments[c].Position) <= 0 ? a : c,
                    segments[b].Position.CompareTo(segments[d].Position) >= 0 ? b : d);
            }
        }
        var sorted = factors?.OrderBy(f => f.At).ToArray() ?? [];
        initialScale = keyframes || sorted.Length == 0 ? 1 : sorted[0].From ?? 1;
        NeedsIndex |= initialScale <= 0;
        zooms = new Zoom[sorted.Length];
        for (int i = 0; i < sorted.Length; i++)
        {
            var (at, scale, duration) = sorted[i];
            CheckTime(at);
            CheckTime(duration);
            CheckedSpeed(scale, keyframes);
            if (keyframes)
            {
                // Retain coincident points. Interpolation arrives at the first and
                // departs from the last, so an instantaneous jump stays instantaneous.
                var next = i + 1 < sorted.Length ? sorted[i + 1] : sorted[i];
                zooms[i] = new(at, scale, next.Scale, next.At - at);
            }
            else
            {
                double from = sorted[i].From ?? (i == 0 ? 1 : zooms[i - 1].AtTime(at));
                zooms[i] = new(at, CheckedSpeed(from), scale, duration);
                NeedsIndex |= duration > 0 && from <= 0;
            }
            NeedsIndex |= scale <= 0;
        }
    }

    private static double CheckedSpeed(double speed, bool fixedPoint = false) =>
        double.IsFinite(speed) && Math.Abs(speed) <= (fixedPoint ? float.MaxValue : 1_000_000)
        ? speed : throw new InvalidDataException("issue.chart.scroll");

    private static void CheckTime(double at)
    {
        if (!double.IsFinite(at) || Math.Abs(at) > 100_000_000)
            throw new InvalidDataException("issue.chart.scroll_time");
    }

    private int Index(double ms)
    {
        int lo = 0, hi = segments.Length;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (segments[mid].At <= ms) lo = mid;
            else hi = mid;
        }
        return lo;
    }

    public double Position(double ms) => Point(ms).Value;

    internal ScrollPoint Point(double ms)
    {
        ref readonly var s = ref segments[Index(ms)];
        double distance = (ms - s.At) * s.Velocity;
        if (!quantized) return new(s.Position.Linear + distance);
        // A seek beyond the final point must not wrap around the signed timeline.
        long delta = long.CreateSaturating(distance * 100);
        long ticks = unchecked(s.Position.Ticks + delta);
        if (((s.Position.Ticks ^ ticks) & (delta ^ ticks)) < 0)
            ticks = delta < 0 ? long.MinValue : long.MaxValue;
        return new(0, ticks);
    }

    public bool IsReversed(double ms) => segments[Index(ms)].Reverse;

    public ScrollBounds Bounds(double start, double end, bool endpointsOnly = false) =>
        Extent(start, end, endpointsOnly).Bounds;

    internal ScrollExtent Extent(double start, double end, bool endpointsOnly = false)
    {
        if (start == end)
        {
            var point = Point(start);
            return new(point, point);
        }
        if (end < start) (start, end) = (end, start);
        var result = ScrollExtent.Between(Point(start), Point(end));
        if (endpointsOnly || extrema.Length == 0) return result;
        int count = segments.Length - 1;
        int left = count + Index(start), right = count + Index(end);
        while (left < right)
        {
            if ((left & 1) != 0) result = result.Include(NodeExtent(left++));
            if ((right & 1) != 0) result = result.Include(NodeExtent(--right));
            left /= 2;
            right /= 2;
        }
        return result;
    }

    private ScrollExtent NodeExtent(int index)
    {
        var (min, max) = extrema[index];
        return new(segments[min].Position, segments[max].Position);
    }

    // Walk both sorted streams once. A factor may be interrupted by another
    // transition, or reach its target before the next event (SM/SSC SPEEDS).
    internal IEnumerable<ScrollSection> Sections(double start, double end)
    {
        int i = Index(start), z = ZoomIndex(start);
        while (start < end)
        {
            double next = i + 1 < segments.Length ? Math.Min(end, segments[i + 1].At) : end;
            if (z + 1 < zooms.Length) next = Math.Min(next, zooms[z + 1].At);
            double from = initialScale, to = initialScale;
            if (z >= 0)
            {
                var zoom = zooms[z];
                double finish = zoom.At + zoom.Duration;
                if (finish > start) next = Math.Min(next, finish);
                from = zoom.AtTime(start, quantized);
                to = zoom.AtTime(next, quantized);
            }
            double velocity = segments[i].Velocity;
            double jump = 0;
            while (i + 1 < segments.Length && segments[i + 1].At <= next)
            {
                if (segments[++i].BeforeJump) jump += segments[i + 1].Position - segments[i].Position;
            }
            yield return new(start, next, velocity, from, to) { JumpAtEnd = jump };
            start = next;
            while (z + 1 < zooms.Length && zooms[z + 1].At <= start) z++;
        }
    }

    private int ZoomIndex(double ms)
    {
        int lo = 0, hi = zooms.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (zooms[mid].At <= ms) lo = mid + 1;
            else hi = mid;
        }
        return lo - 1;
    }

    public double Scale(double ms)
    {
        int i = ZoomIndex(ms);
        return i < 0 ? initialScale : zooms[i].AtTime(ms, quantized);
    }
}
