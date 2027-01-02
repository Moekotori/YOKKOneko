namespace YokkoNeko.Core.Play;

// Signed pixel distances from the receptor. A folded hold can extend beyond both ends.
public readonly record struct NotePlacement(float Head, float Tail, float Min, float Max, bool FlipTail);

// One per play session, built after the lane/hold transformations. Queries use only
// the supplied presentation time and the first unjudged note in each lane.
public sealed class ScrollView
{
    private readonly record struct Axis(ScrollPoint Origin, double Pixels, ScrollBounds Window)
    {
        // Keep head/tail arithmetic finite even when both SV and zoom jump.
        public float Distance(ScrollPoint position) =>
            (float)Math.Clamp((position - Origin) * Pixels, -1e30, 1e30);
    }

    private readonly PlayChart chart;
    private readonly bool constant;
    private readonly ScrollIndex[][]? indices;
    // Only monotonic, continuous tracks use these coordinates. Quaver's integer
    // ticks, separate groups and folded holds stay on the interval-tree path.
    private readonly record struct Endpoints(double Head, double Tail);
    private readonly Endpoints[][]? linearNotes;
    private readonly Axis[] axes;
    private readonly int[] visible;
    private readonly ScrollPoint[]? barPositions;
    private readonly float[] barDistances;
    private double now, upper;

    public ScrollView(PlayChart chart, bool constant, bool includeBars = true)
    {
        this.chart = chart;
        this.constant = constant;
        axes = new Axis[constant ? 1 : chart.Timing.ScrollGroupCount];
        if (!constant && chart.Timing.NeedsVisibilityIndex)
        {
            indices = new ScrollIndex[chart.Keys][];
            for (int lane = 0; lane < chart.Keys; lane++)
                indices[lane] = ScrollIndex.Build(chart.Lane(lane), chart.Timing);
        }
        else if (!constant)
        {
            linearNotes = new Endpoints[chart.Keys][];
            for (int lane = 0; lane < chart.Keys; lane++)
            {
                var notes = chart.Lane(lane);
                var row = linearNotes[lane] = new Endpoints[notes.Length];
                for (int i = 0; i < notes.Length; i++)
                {
                    ref readonly var note = ref notes[i];
                    double head = Point(note.ScrollStartMs).Linear;
                    row[i] = new(head, note.IsHold ? Point(note.ScrollEndMs).Linear : head);
                }
            }
        }
        if (includeBars && chart.Timing.HasExplicitBars)
        {
            // A previously passed bar can return to the field after a reversal.
            // Index dense positive-speed maps and CS too, without the fallback's
            // fixed lookahead or dropping bars just below the receptor.
            var times = chart.Timing.BarTimes;
            var positions = new ScrollPoint[times.Length];
            for (int i = 0; i < positions.Length; i++) positions[i] = Point(times[i]);
            if (indices != null) Array.Sort(positions);
            int unique = 0;
            foreach (var position in positions)
                if (unique == 0 || positions[unique - 1] != position) positions[unique++] = position;
            if (unique < positions.Length) Array.Resize(ref positions, unique);
            barPositions = positions;
        }
        barDistances = includeBars ? new float[barPositions?.Length ?? 128] : [];
        int capacity = 0;
        for (int i = 0; i < chart.Keys; i++) capacity = Math.Max(capacity, chart.Lane(i).Length);
        visible = new int[capacity];
    }

    public double Position(double ms, int group = 0) => Point(ms, group).Value;
    public double StartTime(in Note note) => constant ? note.StartMs : note.ScrollStartMs;
    public double EndTime(in Note note) => constant ? note.EndMs : note.ScrollEndMs;
    private ScrollPoint Point(double ms, int group = 0) => constant ? new(ms) : chart.Timing.Point(ms, group);

    public void BeginFrame(double ms, double pixelsPerMs, double minDistance, double maxDistance)
    {
        now = ms;
        upper = maxDistance;
        for (int i = 0; i < axes.Length; i++)
        {
            var origin = Point(ms, i);
            double pixels = constant ? pixelsPerMs : pixelsPerMs * chart.Timing.ScrollScale(ms, i);
            var window = pixels == 0
                ? new ScrollBounds(double.NegativeInfinity, double.PositiveInfinity)
                : ScrollBounds.Between(minDistance / pixels, maxDistance / pixels);
            axes[i] = new(origin, pixels, window);
        }
    }

    // The scratch span is valid until the next lane query.
    public ReadOnlySpan<int> VisibleNotes(int lane, int first, bool holding) =>
        VisibleNotes(lane, first, first + (holding ? 1 : 0));

    public ReadOnlySpan<int> VisibleNotes(int lane, int first, int heldEnd, bool keepHead = false)
    {
        var notes = chart.Lane(lane);
        if (first >= notes.Length) return [];
        int count = 0;
        // A shorter nested hold or tap may have finished before the first hold.
        // An unbroken timed hold may still need its head while awaiting release.
        for (; first < heldEnd; first++)
            if (notes[first].IsHold && (EndTime(notes[first]) > now || keepHead && first == heldEnd - 1))
                visible[count++] = first;
        if (indices == null)
        {
            var row = linearNotes?[lane];
            ref readonly var axis = ref axes[0];
            for (int i = first; i < notes.Length; i++)
            {
                double head = row == null ? notes[i].StartMs : row[i].Head;
                if (axis.Distance(new(head)) > upper) break;
                visible[count++] = i;
            }
        }
        else
        {
            foreach (var tree in indices[lane])
            {
                ref readonly var axis = ref axes[tree.Group];
                tree.Query(first, axis.Origin, axis.Window, axis.Pixels, visible, ref count);
            }
            // Draw the next note last, including a held head covered by a stopped stack.
            visible.AsSpan(0, count).Sort();
            visible.AsSpan(0, count).Reverse();
        }
        return visible.AsSpan(0, count);
    }

    public NotePlacement Project(int lane, int index, bool holding)
    {
        if (linearNotes == null) return Project(chart.Lane(lane)[index], holding);
        ref readonly var endpoints = ref linearNotes[lane][index];
        ref readonly var axis = ref axes[0];
        float head = holding ? 0 : axis.Distance(new(endpoints.Head));
        float tail = chart.Lane(lane)[index].IsHold ? axis.Distance(new(endpoints.Tail)) : head;
        return new(head, tail, Math.Min(head, tail), Math.Max(head, tail), false);
    }

    public NotePlacement Project(in Note note, bool holding)
    {
        return ProjectSpan(StartTime(note), EndTime(note), note.ScrollGroup, holding, note.IsHold);
    }

    // Only the already consumed part is masked. An early grip leaves the
    // original head moving, and a break sends the remaining span past the line.
    public NotePlacement ProjectHeldSpan(int lane, int index, double? displayBreakMs)
    {
        ref readonly var note = ref chart.Lane(lane)[index];
        double start = StartTime(note);
        if (now >= EndTime(note)) return default;
        if (displayBreakMs is not double release || release >= now)
            return Project(lane, index, now >= start);
        return ProjectSpan(Math.Max(start, release), EndTime(note), note.ScrollGroup);
    }

    // Draw measured error relative to the visible edge. A zero-error mark
    // must stay on the note even at a fractional discontinuity.
    public (float Target, float Hit) ProjectOffset(in OffsetPoint mark)
    {
        int group = constant ? 0 : mark.ScrollGroup;
        double target = constant ? mark.TargetMs : mark.TargetMs + (double)mark.ScrollFraction;
        ref readonly var axis = ref axes[group];
        return (axis.Distance(Point(target, group)), axis.Distance(Point(target + mark.ErrorMs, group)));
    }

    // Replay edges share the chart's SV, reverse sections and zoom without
    // quantising fractional input times to whole milliseconds.
    public NotePlacement ProjectSpan(double start, double end, int scrollGroup, bool holding = false, bool hold = true)
    {
        int group = constant ? 0 : scrollGroup;
        ref readonly var axis = ref axes[group];
        bool pinned = holding && (indices == null || now >= start);
        float head = pinned ? 0 : axis.Distance(Point(start, group));
        if (!hold) return new(head, head, head, head, false);
        float tail = axis.Distance(Point(end, group));
        if (indices == null) return new(head, tail, Math.Min(head, tail), Math.Max(head, tail), false);
        var range = chart.Timing.Extent(pinned ? now : start, end, group);
        float a = axis.Distance(range.Min), b = axis.Distance(range.Max);
        bool flip = chart.Timing.ScrollReversed(end, group) ^ (axis.Pixels < 0);
        return new(head, tail, Math.Min(a, b), Math.Max(a, b), flip);
    }

    public ReadOnlySpan<float> VisibleBars()
    {
        ref readonly var axis = ref axes[0];
        int count = 0;
        if (barPositions != null)
        {
            int lo = 0, hi = barPositions.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (barPositions[mid] - axis.Origin < axis.Window.Min) lo = mid + 1;
                else hi = mid;
            }
            for (int i = lo; i < barPositions.Length && barPositions[i] - axis.Origin <= axis.Window.Max; i++)
            {
                float distance = axis.Distance(barPositions[i]);
                if (count == 0 || Math.Abs(distance - barDistances[count - 1]) >= .5f)
                    barDistances[count++] = distance;
                if (axis.Pixels == 0) break;
            }
        }
        else
        {
            double bar = now - .001;
            while (count < barDistances.Length)
            {
                bar = chart.Timing.NextBar(bar);
                if (bar > chart.EndMs) break;
                float distance = axis.Distance(Point(bar));
                if (distance > upper) break;
                barDistances[count++] = distance;
            }
        }
        return barDistances.AsSpan(0, count);
    }
}
