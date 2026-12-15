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
                if (invert)
                {
                    if (j + 1 == column.Length) break;
                    int next = column[j + 1].StartMs;
                    double gap = Math.Min((next - note.StartMs) / 2d, chart.Timing.PeriodAt(next) / 4);
                    note = note with { EndMs = next - (int)Math.Floor(gap) };
                }
                if (taps) note = note with { EndMs = note.StartMs };
                notes.Add(note);
            }
        }
        if (notes.Count == 0) throw new InvalidDataException("反转需要至少一轨有两个音符，请关闭 IN");
        return new(chart.Keys, notes, chart.Timing, chart.DrainRate, chart.OverallDifficulty);
    }

    public static PlayInput[] AutoInputs(PlayChart chart)
    {
        var inputs = new PlayInput[2 * chart.Count];
        int index = 0;
        for (int i = 0; i < chart.Keys; i++)
        {
            var lane = chart.Lane(i);
            for (int j = 0; j < lane.Length; j++)
            {
                var note = lane[j];
                double release = note.IsHold ? note.EndMs : note.StartMs + 45;
                if (j + 1 < lane.Length) release = Math.Min(release, lane[j + 1].StartMs);
                inputs[index++] = new(note.StartMs, i, true);
                inputs[index++] = new(release, i, false);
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
