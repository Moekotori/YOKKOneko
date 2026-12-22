using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Mods;

public static class ManiaBeatmapModTransformer
{
    public static PlayChart Apply(PlayChart chart, ManiaModSet mods)
    {
        if (mods.KeyConversionTarget != null || mods.HasDualStages)
            throw new NotSupportedException("键数转换需要 osu!standard 源谱面");
        bool invert = mods.Contains(ManiaModId.Invert), taps = mods.Contains(ManiaModId.HoldOff);
        bool mirror = mods.Contains(ManiaModId.Mirror);
        if (!invert && !taps && !mirror && !mods.RandomSeed.HasValue) return chart;

        // Match YOKKO's seeded global permutation, then mirror the target lanes.
        var lanes = Enumerable.Range(0, chart.Keys).ToArray();
        if (mods.RandomSeed is int seed)
        {
            var random = new Random(seed);
            lanes = lanes.OrderBy(_ => random.Next()).ToArray();
        }
        var notes = new List<Note>(chart.Count);
        for (int i = 0; i < lanes.Length; i++)
        {
            int target = mirror ? chart.Keys - 1 - lanes[i] : lanes[i];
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
        if (notes.Count == 0) throw new InvalidDataException("反转需要至少一轨有两个音符，请关闭 IN");
        return new(chart.Keys, notes, chart.Timing, chart.DrainRate, chart.OverallDifficulty, chart.Samples,
            allowStacks: chart.HasStacks);
    }

    public static PlayInput[] AutoInputs(PlayChart chart)
    {
        // Count roll pulses before allocating. A long roll must not grow and copy the
        // entire input trace, and mines never require a generated key event.
        const int interval = Judgement.RollIntervalMs / 2;
        int pairs = chart.Count;
        for (int i = 0; i < chart.Keys; i++)
        {
            var notes = chart.Lane(i);
            for (int j = 0; j < notes.Length; j++)
            {
                ref readonly var note = ref notes[j];
                if (note.Kind == NoteKind.Mine) pairs--;
                if (note.Kind == NoteKind.Roll) pairs += (note.EndMs - note.StartMs - 1) / interval;
                if (chart.StackSize(i) == 0) continue;
                int last = PlayChart.LastConnected(notes, j, out _);
                pairs -= last - j;
                j = last;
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
                int tail = note.EndMs;
                if (chart.StackSize(i) > 0) j = PlayChart.LastConnected(lane, j, out tail);
                double release = tail > note.StartMs ? tail : note.StartMs + 45;
                if (tail == note.StartMs && j + 1 < lane.Length)
                    release = Math.Min(release, (note.StartMs + lane[j + 1].StartMs) * .5);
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
}
