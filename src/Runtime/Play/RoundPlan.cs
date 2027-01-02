using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// All offsets are chart milliseconds, regardless of rate. Positive means later.
// Presentation never feeds back into judgement or the replay trace.
public sealed record RoundPlan(int GlobalMs = 0, int SongMs = 0, int StableMs = 0, int VisualMs = 0,
    int MusicPercent = 100, int HitPercent = 100, PracticeRange? Practice = null)
{
    public StarAlgorithm Stars { get; init; } = StarAlgorithm.Sunny;
    public bool? NoPause { get; init; }
    public bool MarkedSv { get; init; }
    public double? PersonalTarget { get; init; }
    public YokkoNeko.Core.Dans.DanChallenge? Dan { get; init; }
    public YokkoNeko.Core.Dans.DanSong[] DanSongs { get; init; } = [];
    public int? RecordedOffset { get; init; }
    public static int ClampSong(int ms) => Math.Clamp(ms, -1000, 1000);
    public static int ClampStable(int ms) => Math.Clamp(ms, -1500, 1500);
    public static int TotalOffset(int global, int song, int stable) =>
        Math.Clamp(global, -500, 500) + ClampSong(song) + ClampStable(stable);
    public int OffsetMs => RecordedOffset is int recorded ? Math.Clamp(recorded, -3000, 3000) :
        TotalOffset(GlobalMs, SongMs, StableMs);
    public int DisplayDelayMs => Math.Clamp(VisualMs, -500, 500);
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
    public ReadOnlyMemory<PlayInput> Snapshot()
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
