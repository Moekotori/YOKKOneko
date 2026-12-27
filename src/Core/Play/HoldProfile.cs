namespace YokkoNeko.Core.Play;

// Chart-time structure. Simultaneous releases count distinct keys. Adjacent
// holds sharing a boundary do not overlap, nor do nested holds in one column.
public readonly record struct HoldProfile(int Count, int Keys, double Ratio, double Overlap,
    int PeakHeld, int PeakRelease, int ReleasesPerSecond, int P90Ms, int BusyMs, int ReleaseMs,
    int Alternations, int AlternateMs)
{
    public static HoldProfile Measure(PlayChart chart, CancellationToken token = default)
    {
        var edges = new List<(int At, int Lane, int Change)>();
        var durations = new List<int>();
        int keys = 0, heads = 0;
        for (int lane = 0; lane < chart.Keys; lane++)
        {
            if (chart.Bms.IsScratch(lane)) continue;
            keys++;
            foreach (ref readonly var note in chart.Lane(lane))
            {
                if ((heads & 1023) == 0) token.ThrowIfCancellationRequested();
                if (note.Kind is NoteKind.Mine or NoteKind.Lift) continue;
                heads++;
                if (!note.IsHold || note.Kind == NoteKind.Roll) continue;
                edges.Add((note.StartMs, lane, 1));
                edges.Add((note.EndMs, lane, -1));
                durations.Add(note.EndMs - note.StartMs);
            }
        }
        if (durations.Count == 0) return default;
        edges.Sort();
        token.ThrowIfCancellationRequested();
        durations.Sort();
        Span<int> active = stackalloc int[PlayChart.MaxLanes];
        active.Clear();
        int down = 0, peak = 0, chord = 0, busiest = 0, release = 0, previous = edges[0].At;
        int overlap = 0, held = 0, density = 0;
        var tails = new Queue<(int At, int Count)>();
        int window = 0;
        var switches = new Queue<int>();
        int previousSide = 0, sideTime = 0, alternations = 0, alternateMs = 0;
        for (int i = 0; i < edges.Count;)
        {
            token.ThrowIfCancellationRequested();
            int at = edges[i].At, released = 0, side = 0;
            if (down > 0) held += at - previous;
            if (down > 1) overlap += at - previous;
            while (i < edges.Count && edges[i].At == at)
            {
                var edge = edges[i++];
                if (edge.Change > 0)
                {
                    if (active[edge.Lane]++ == 0) down++;
                    // Split the playable columns, ignoring centre-key heads.
                    int column = edge.Lane - (chart.Bms.Manual ? 1 : 0);
                    int distance = 2 * column + 1 - keys;
                    side |= distance < 0 ? 1 : distance > 0 ? 2 : 0;
                }
                else if (--active[edge.Lane] == 0)
                {
                    released++;
                    down--;
                }
            }
            // Only distinct, one-sided LN starts qualify. A two-sided chord
            // ends the run. Both starts of a switch must fit within the second.
            if (side != 0)
            {
                if (side != 3 && previousSide != 0 && side != previousSide)
                {
                    switches.Enqueue(sideTime);
                    while (switches.TryPeek(out int start) && at - start >= 1000) switches.Dequeue();
                    if (switches.Count > alternations) { alternations = switches.Count; alternateMs = at; }
                }
                previousSide = side == 3 ? 0 : side;
                sideTime = at;
            }
            if (down > peak) { busiest = at; peak = down; }
            if (released > chord) { release = at; chord = released; }
            if (released != 0)
            {
                while (tails.TryPeek(out var old) && at - old.At >= 1000) window -= tails.Dequeue().Count;
                tails.Enqueue((at, released));
                window += released;
                density = Math.Max(density, window);
            }
            previous = at;
        }
        return new(durations.Count, keys, (double)durations.Count / heads, (double)overlap / Math.Max(1, held),
            peak, chord, density, durations[(9 * durations.Count - 1) / 10], busiest, release, alternations, alternateMs);
    }
}
