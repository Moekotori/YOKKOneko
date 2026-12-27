using YokkoNeko.Core.Play;

internal sealed record LazerReleaseBoundary(int Lane, double At, int Tail, int Grade, int Alternative);

// The legacy encoder writes integer timestamps. Keep the measured judgement
// intact and test two other legal timings for ambiguous releases. This code
// never receives the reference score or modifies the imported input array.
internal sealed record LazerTimingBounds(int[] Promotions, int[] Demotions, LazerReleaseBoundary[] Samples)
{
    public bool Contains(int[] observed, int[] reference)
    {
        if (observed.Sum() != reference.Sum()) return false;
        // A swap between grades k and k+1 changes just one cumulative count.
        int delta = 0;
        for (int k = 0; k < Promotions.Length; k++)
        {
            delta += reference[k] - observed[k];
            if (delta > Promotions[k] || delta < -Demotions[k]) return false;
        }
        return true;
    }

    public static LazerTimingBounds Measure(PlayChart chart, PlayReplay replay, Result measured)
    {
        Judgement NewJudge() => new(chart, replay.Mods, replay.Profile) { ContinueAfterFailure = true };
        var baseline = NewJudge();
        var better = NewJudge();
        var worse = NewJudge();
        int[] up = new int[5], down = new int[5];
        var samples = new List<LazerReleaseBoundary>();
        var keys = new bool[chart.Keys];
        var events = replay.Inputs;
        for (int first = 0, end; first < events.Length; first = end)
        {
            double stamp = events[first].TimeMs;
            double at = stamp + (replay.UsesChartTime ? 0 : chart.ReplayOffsetMs);
            end = first + 1;
            while (end < events.Length && events[end].TimeMs == stamp) end++;
            baseline.Advance(at);
            int candidate = -1, lane = -1, tail = 0, grade = 0, other = 0;
            for (int i = first; i < end; i++)
            {
                var input = events[i] with { TimeMs = at };
                int key = input.Lane;
                bool held = baseline.Holding(key);
                var notes = baseline.Remaining(key);
                int target = held && !notes.IsEmpty ? notes[0].EndMs : 0;
                int count = baseline.Result.Count;
                var head = baseline.Apply(input);
                if (input.Down)
                {
                    keys[key] = head is { IsHold: true } && baseline.Holding(key);
                    continue;
                }
                bool uncapped = keys[key] && held;
                keys[key] = false;
                if (!uncapped || baseline.Result.Count != count + 1) continue;
                // A change larger than a quarter millisecond crosses a .25/.75
                // release boundary while still rounding to the same integer.
                var windows = baseline.Rules.Release;
                int actual = (int)baseline.LastGrade;
                double shift = Math.CopySign(.375, target - at);
                int closer = (int)windows.RateAt(at + shift, target);
                int farther = (int)windows.RateAt(at - shift, target);
                if (farther != closer + 1 || farther >= (int)Grade.Miss ||
                    (actual != closer && actual != farther)) continue;
                // Keep simultaneous edges together, with a single ambiguous
                // tail per timestamp so every counted transition is independent.
                candidate = candidate == -1 ? i : -2;
                lane = key;
                tail = target;
                grade = actual;
                other = actual == closer ? farther : closer;
            }
            double positive = 0, negative = 0;
            if (candidate >= 0)
            {
                double adjustment = Math.CopySign(.375, tail - at);
                if (grade > other) { positive = adjustment; up[other]++; }
                else { negative = -adjustment; down[grade]++; }
                if (samples.Count < 6) samples.Add(new(lane, at, tail, grade, other));
            }
            for (int i = first; i < end; i++)
            {
                better.Apply(events[i] with { TimeMs = at + positive });
                worse.Apply(events[i] with { TimeMs = at + negative });
            }
        }

        double finish = Math.Max(chart.EndMs, baseline.TimeMs) + 5000;
        baseline.Advance(finish);
        better.Advance(finish);
        worse.Advance(finish);
        if (baseline.Result != measured) throw new Exception("Playback changed under event-by-event evaluation");
        CheckEndpoint(better.Result, up, 1);
        CheckEndpoint(worse.Result, down, -1);
        return new(up, down, samples.ToArray());

        void CheckEndpoint(Result endpoint, int[] changes, int sign)
        {
            int delta = 0;
            foreach (var hit in Enum.GetValues<Grade>())
            {
                delta += endpoint.Hits(hit) - measured.Hits(hit);
                if (delta != (hit == Grade.Miss ? 0 : sign * changes[(int)hit]) ||
                    endpoint.Combo != measured.Combo || endpoint.MaxCombo != measured.MaxCombo)
                    throw new Exception($"Non-isolated timing boundary on {replay.ChartKey} at {hit}");
            }
        }
    }
}
