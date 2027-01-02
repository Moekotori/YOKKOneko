using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Mods;

public static class ManiaBeatmapModTransformer
{
    public static PlayChart Apply(PlayChart chart, ManiaModSet mods, ReadOnlySpan<int> recordedLanes = default)
    {
        if (mods.KeyConversionTarget != null || mods.HasDualStages)
            throw new NotSupportedException("issue.mods.convert");
        if (mods.Drill is { } drill) chart = PracticePatterns.Apply(chart, drill);
        bool invert = mods.Contains(ManiaModId.Invert) && HasInvertibleGap(chart);
        bool taps = mods.Contains(ManiaModId.HoldOff);
        bool mirror = mods.Contains(ManiaModId.Mirror);
        if (!invert && !taps && !mirror && !mods.RandomSeed.HasValue && recordedLanes.IsEmpty) return chart;
        if (!recordedLanes.IsEmpty && recordedLanes.Length != chart.Keys)
            throw new InvalidDataException("issue.mods.layout");
        var lanes = recordedLanes.IsEmpty ? Arrange(chart, mods, mirror) : recordedLanes.ToArray();
        var bms = chart.Bms;
        var notes = new List<Note>(chart.Count);
        for (int i = 0; i < lanes.Length; i++)
        {
            int target = lanes[i];
            var column = chart.Lane(i);
            for (int j = 0; j < column.Length; j++)
            {
                var note = column[j] with { Lane = target };
                if (invert && note.Kind is NoteKind.Normal or NoteKind.Roll)
                {
                    if (j + 1 == column.Length) break;
                    int next = column[j + 1].StartMs;
                    double gap = Math.Min((next - note.StartMs) / 2d, chart.Timing.PeriodAt(next) / 4);
                    note = note with { EndMs = next - (int)Math.Floor(gap) };
                }
                if (taps && note.IsHold) note = note with { EndMs = note.StartMs, Kind = NoteKind.Normal };
                notes.Add(note);
            }
        }
        var samples = chart.Samples;
        if (samples.KeyChanges.Length > 0)
            samples = samples with { KeyChanges = Array.ConvertAll(samples.KeyChanges, k => k with { Lane = lanes[k.Lane] }) };
        return new(chart.Keys, notes, chart.Timing, chart.DrainRate, chart.OverallDifficulty, samples,
            allowStacks: chart.HasStacks, bms: bms, minimumEndMs: bms.Automatic ? chart.EndMs : 0)
            { Storyboard = chart.Storyboard?.RemapBgaKeys(lanes), AudioLeadInMs = chart.AudioLeadInMs, ReplayOffsetMs = chart.ReplayOffsetMs,
                HoldMode = chart.HoldMode, ScrollProfile = chart.ScrollProfile, Breaks = chart.Breaks };
    }

    public static bool SameArrangement(PlayChart chart, ManiaModSet mods, PlayReplay replay)
    {
        if (mods.Drill != replay.Mods.Drill ||
            mods.Contains(ManiaModId.Invert) != replay.Mods.Contains(ManiaModId.Invert) ||
            mods.Contains(ManiaModId.HoldOff) != replay.Mods.Contains(ManiaModId.HoldOff)) return false;
        var ours = Arrange(chart, mods, mods.Contains(ManiaModId.Mirror));
        var theirs = replay.LaneMap.IsEmpty
            ? Arrange(chart, replay.Mods, replay.Mods.Contains(ManiaModId.Mirror)) : replay.LaneMap;
        return theirs.SequenceEqual(ours);
    }

    // Keep turntables fixed and shuffle the two keyboard decks independently.
    private static int[] Arrange(PlayChart chart, ManiaModSet mods, bool mirror)
    {
        var lanes = Enumerable.Range(0, chart.Keys).ToArray();
        var random = mods.RandomSeed is int seed ? new Random(seed) : null;
        var bms = chart.Bms;
        bool separate = bms.Manual || bms.Double;
        int width = separate ? bms.Width : chart.Keys;
        for (int side = 0; side < bms.Sides; side++)
        {
            int first = (separate ? bms.FirstKey : 0) + side * width;
            if (random != null)
                Enumerable.Range(first, width).OrderBy(_ => random.Next()).ToArray().CopyTo(lanes, first);
            if (mirror)
                for (int j = first; j < first + width; j++) lanes[j] = 2 * first + width - 1 - lanes[j];
        }
        return lanes;
    }

    // IN normally drops each column's last head. With no gap anywhere that would
    // erase the whole chart (or leave only special notes). Keep the original rhythm.
    private static bool HasInvertibleGap(PlayChart chart)
    {
        for (int i = 0; i < chart.Keys; i++)
        {
            var lane = chart.Lane(i);
            for (int j = 1; j < lane.Length; j++)
                if (lane[j - 1].Kind is NoteKind.Normal or NoteKind.Roll && lane[j].StartMs > lane[j - 1].StartMs)
                    return true;
        }
        return false;
    }

    public static PlayInput[] AutoInputs(PlayChart chart, ManiaModSet? mods = null, JudgementProfile? profile = null)
    {
        chart = chart.ForJudgement(profile);
        // Count roll pulses before allocating. A long roll must not grow and copy the
        // entire input trace, and mines never require a generated key event.
        var rules = new JudgementRules(profile ?? JudgementProfile.Default, chart.OverallDifficulty, mods, chart.ChargeNotes);
        int interval = (int)(rules.RollMs / 2);
        int pairs = 0;
        for (int i = 0; i < chart.Keys; i++)
        {
            var notes = chart.Lane(i);
            for (int j = 0; j < notes.Length; j++)
            {
                ref readonly var note = ref notes[j];
                if (note.Kind == NoteKind.Mine) continue;
                pairs++;
                if (note.Kind == NoteKind.Lift) continue;
                if (note.Kind == NoteKind.Roll) pairs += (note.EndMs - note.StartMs - 1) / interval;
                ReleaseTime(notes, ref j, chart.StackSize(i) > 0, rules);
            }
        }
        var inputs = new PlayInput[2 * pairs];
        int cursor = 0;
        for (int i = 0; i < chart.Keys; i++)
        {
            var lane = chart.Lane(i);
            for (int j = 0; j < lane.Length; j++)
            {
                var note = lane[j];
                if (note.Kind == NoteKind.Mine) continue;
                if (note.Kind == NoteKind.Lift)
                {
                    double press = note.StartMs - 45;
                    if (j > 0) press = Math.Max(press, (lane[j - 1].EndMs + note.StartMs) * .5);
                    inputs[cursor++] = new(press, i, true);
                    inputs[cursor++] = new(note.StartMs, i, false);
                    continue;
                }
                double release = ReleaseTime(lane, ref j, chart.StackSize(i) > 0, rules);
                inputs[cursor++] = new(note.StartMs, i, true);
                if (note.Kind == NoteKind.Roll)
                    for (int pulse = note.StartMs + interval; pulse < note.EndMs; pulse += interval)
                    {
                        inputs[cursor++] = new(pulse - 45, i, false);
                        inputs[cursor++] = new(pulse, i, true);
                    }
                inputs[cursor++] = new(release, i, false);
            }
        }
        Array.Sort(inputs, static (a, b) =>
        {
            int order = a.TimeMs.CompareTo(b.TimeMs);
            if (order == 0) order = a.Down.CompareTo(b.Down);
            return order != 0 ? order : a.Lane.CompareTo(b.Lane);
        });
        return inputs;
    }

    // Both passes must consume exactly the same heads. A release inside the next
    // lift's window would hit it early, so keep the key down until the lift itself.
    private static double ReleaseTime(ReadOnlySpan<Note> lane, ref int index, bool stacked, JudgementRules rules)
    {
        int start = lane[index].StartMs, tail = lane[index].EndMs;
        if (stacked) index = PlayChart.LastConnected(lane, index, out tail);
        double release = tail > start ? tail : start + 45;
        if (index + 1 == lane.Length) return release;
        ref readonly var next = ref lane[index + 1];
        if (tail == start) release = Math.Min(release, (start + next.StartMs) * .5);
        if (rules.TimedRelease && tail > start && lane[index].Kind != NoteKind.Roll &&
            next.Kind == NoteKind.Lift && next.StartMs > tail) return tail;
        if (next.Kind == NoteKind.Lift && next.StartMs - release <= rules.EarlyMiss)
        {
            index++;
            return next.StartMs;
        }
        // At an exact tail/mine boundary the key must be up before the mine is tested.
        return next.Kind == NoteKind.Mine && tail == next.StartMs ? Math.BitDecrement(release) : release;
    }
}
