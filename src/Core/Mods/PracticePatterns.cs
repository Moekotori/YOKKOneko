using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Mods;

// One deterministic pass per prepared chart. Keep the original onset rows
// and sample triggers. Added chord heads have no second copy of the sound.
internal static class PracticePatterns
{
    public static PlayChart Apply(PlayChart chart, ManiaModId drill)
    {
        int keys = chart.Keys;
        if (keys is not (4 or 7) || chart.Bms != default || chart.ChargeNotes)
            throw new InvalidDataException("issue.mods.drill_chart");
        var output = new List<Note>(chart.Count);
        Span<int> index = stackalloc int[keys];
        index.Clear();
        Span<Note> row = stackalloc Note[keys];
        int run = 0, group = 0, last = int.MinValue, nextFinger = 0;
        for (int number = 0; ; number++)
        {
            int at = int.MaxValue;
            for (int lane = 0; lane < keys; lane++)
            {
                var notes = chart.Lane(lane);
                if (index[lane] < notes.Length) at = Math.Min(at, notes[index[lane]].StartMs);
            }
            if (at == int.MaxValue) break;
            int count = 0;
            for (int lane = 0; lane < keys; lane++)
            {
                var notes = chart.Lane(lane);
                while (index[lane] < notes.Length && notes[index[lane]].StartMs == at)
                {
                    ref readonly var head = ref notes[index[lane]++];
                    if (head.Kind != NoteKind.Normal || count == keys)
                        throw new InvalidDataException("issue.mods.drill_chart");
                    row[count++] = head;
                }
            }
            if (number > 0 && (run == 6 || at - last > chart.Timing.PeriodAt(at) * 1.5))
            {
                run = 0;
                group++;
            }
            int width = drill == ManiaModId.DrillChord ? Math.Max(2, count) : count;
            if (output.Count + width > 250_000) throw new InvalidDataException("issue.mods.drill_size");
            for (int j = 0; j < width; j++)
            {
                var note = row[j % count];
                int lane = drill switch
                {
                    ManiaModId.DrillJack => (group + j) % keys,
                    ManiaModId.DrillChord => (number + j * (keys / 2 + 1)) % keys,
                    ManiaModId.DrillSwitch => SwitchLane(keys, number, j),
                    _ => (nextFinger + j) % keys
                };
                output.Add(note with { Lane = lane, EndMs = at,
                    Sample = j < count ? note.Sample : new HitSample { Muted = true } });
            }
            nextFinger = (nextFinger + width) % keys;
            run++;
            last = at;
        }
        if (drill == ManiaModId.DrillHold) Sustain(output, chart);
        return new(keys, output, chart.Timing, chart.DrainRate, chart.OverallDifficulty, chart.Samples)
        {
            Storyboard = chart.Storyboard, AudioLeadInMs = chart.AudioLeadInMs,
            ReplayOffsetMs = chart.ReplayOffsetMs, ScrollProfile = chart.ScrollProfile, Breaks = chart.Breaks
        };
    }

    // Alternate left/right lead, changing fingers every four rows. On full
    // chords, spill into the opposite hand without repeating a column.
    private static int SwitchLane(int keys, int row, int index)
    {
        int half = keys / 2;
        if (index >= 2 * half) return half;
        int lane = (row / 4 + index % half) % half;
        return ((row & 1) == 0) == (index < half) ? lane : keys - 1 - lane;
    }

    private static void Sustain(List<Note> notes, PlayChart chart)
    {
        Span<int> next = stackalloc int[chart.Keys];
        next.Fill(int.MaxValue);
        bool extended = false;
        for (int i = notes.Count - 1; i >= 0; i--)
        {
            var note = notes[i];
            int beat = Math.Clamp((int)Math.Round(chart.Timing.PeriodAt(note.StartMs)), 160, 1200);
            int target = note.StartMs + beat * (i % 3 == 0 ? 4 : 3) / 4;
            int end = Math.Min(Math.Min(target, chart.EndMs), next[note.Lane] - Math.Clamp(beat / 8, 40, 100));
            if (end - note.StartMs >= 90)
            {
                notes[i] = note with { EndMs = end };
                extended = true;
            }
            next[note.Lane] = note.StartMs;
        }
        if (!extended) throw new InvalidDataException("issue.mods.drill_spacing");
    }
}
