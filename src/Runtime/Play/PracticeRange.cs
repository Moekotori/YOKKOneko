using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public sealed record PracticeRange(int StartMs, int EndMs, bool Loop)
{
    internal bool UseSongIntro { get; private init; }
    internal int? CountdownTargetMs => UseSongIntro ? null : StartMs;

    public static PracticeRange SingleSong(int earliestMs, int endMs, int firstNoteMs, double rate)
    {
        // Retain the real intro for a standalone file or the first song.
        int start = earliestMs == 0 ? 0 : Math.Max(earliestMs, (int)PlayIntro.ApproachStart(firstNoteMs, rate));
        return new(start, endMs, false) { UseSongIntro = true };
    }

    public PlayChart Slice(PlayChart chart)
    {
        if (StartMs < 0 || StartMs >= EndMs || StartMs > chart.EndMs || EndMs > 86_400_001)
            throw new InvalidDataException("issue.practice.range");
        var notes = new List<Note>();
        for (int i = 0; i < chart.Keys; i++)
            foreach (var note in chart.Lane(i))
            {
                if (note.StartMs >= EndMs) break;
                if (note.StartMs < StartMs && note.EndMs <= StartMs) continue;
                notes.Add(note with { StartMs = Math.Max(StartMs, note.StartMs), EndMs = Math.Min(EndMs, note.EndMs) });
            }
        if (notes.Count == 0) throw new InvalidDataException("issue.practice.empty");
        // Keep absolute coordinates for tempo, SV, storyboard and the device. Never replay skipped effects.
        var samples = chart.Samples with { Cues = chart.Samples.Cues.Where(c => c.At >= StartMs && c.At < EndMs).ToArray() };
        return new(chart.Keys, notes, chart.Timing, chart.DrainRate, chart.OverallDifficulty, samples, chart.HasStacks, chart.Bms)
            { Storyboard = chart.Storyboard, HoldMode = chart.HoldMode,
              AudioLeadInMs = UseSongIntro && StartMs == 0 ? chart.AudioLeadInMs : 0 };
    }
}
