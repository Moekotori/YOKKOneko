using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// All offsets are chart milliseconds, regardless of rate. Positive means later.
// Presentation never feeds back into judgement or the replay trace.
public sealed record RoundPlan(int GlobalMs = 0, int SongMs = 0, int StableMs = 0, int VisualMs = 0,
    int MusicPercent = 100, int HitPercent = 100, PracticeRange? Practice = null)
{
    public StarAlgorithm Stars { get; init; } = StarAlgorithm.Sunny;
    public YokkoNeko.Core.Dans.DanChallenge? Dan { get; init; }
    public int? RecordedOffset { get; init; }
    public static int ClampSong(int ms) => Math.Clamp(ms, -1000, 1000);
    public static int ClampStable(int ms) => Math.Clamp(ms, -1500, 1500);
    public static int TotalOffset(int global, int song, int stable) =>
        Math.Clamp(global, -500, 500) + ClampSong(song) + ClampStable(stable);
    public int OffsetMs => RecordedOffset is int recorded ? Math.Clamp(recorded, -3000, 3000) :
        TotalOffset(GlobalMs, SongMs, StableMs);
    public int DisplayDelayMs => Math.Clamp(VisualMs, -500, 500);
}

public sealed record PracticeRange(int StartMs, int EndMs, bool Loop)
{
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
            { Storyboard = chart.Storyboard, HoldMode = chart.HoldMode };
    }
}

public sealed class RoundRecording
{
    private PlayInput[] buffer;
    private bool shared;
    private int count;
    public bool Overflowed { get; private set; }
    public ReadOnlySpan<PlayInput> Inputs => buffer.AsSpan(0, count);

    public RoundRecording(PlayChart chart)
    {
        long edges = chart.Count * 5L + 8192;
        for (int lane = 0; lane < chart.Keys; lane++)
            foreach (var note in chart.Lane(lane))
                if (note.Kind == NoteKind.Roll) edges += (note.EndMs - note.StartMs) / 80;
        buffer = new PlayInput[Math.Min(2_000_000, edges)];
    }

    // A stopped round may be reviewed while a retry is being prepared.
    internal ReadOnlyMemory<PlayInput> Snapshot()
    {
        shared = true;
        return buffer.AsMemory(0, count);
    }

    public void Reset()
    {
        if (shared) buffer = new PlayInput[buffer.Length];
        shared = false;
        count = 0;
        Overflowed = false;
    }

    public void Add(PlayInput input)
    {
        if (count == buffer.Length) { Overflowed = true; return; }
        buffer[count++] = input;
    }
}
