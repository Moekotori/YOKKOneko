using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Core.Play;

public enum NoteKind : byte { Normal, Roll, Lift, Mine }

public readonly record struct Note(int Lane, int StartMs, int EndMs)
{
    public byte BeatColor { get; init; }
    // BMS D/E values in half-percent units. Zero keeps the selected gauge's default damage.
    public byte MineDamage { get; init; }
    public HitSample Sample { get; init; }
    public NoteKind Kind { get; init; }
    public int ScrollGroup { get; init; }
    public bool IsHold => EndMs > StartMs;
}

public readonly record struct HitSample(byte Flags, byte Normal, byte Addition, byte Volume)
{
    public bool Muted { get; init; }
    public int Layer { get; init; }
    public int SampleIndex { get; init; }
}

// One-based references leave zero available for a skin-only hit.
public readonly record struct SampleLayer(int File, byte Volume, int Next, byte Replaces, int Slice = 0);
// One-based slice IDs identify a single sound channel at one pulse, including chords.
public readonly record struct SampleSlice(int File, double StartMs, double EndMs);
public readonly record struct SampleCue(double At, int Layer, StoryLayer StoryLayer = StoryLayer.Background);
public readonly record struct KeyChange(int Lane, double At, int Layer);
public sealed record ChartSamples(string[] Files, SampleLayer[] Layers, SampleCue[] Cues)
{
    public bool HasStoryboardCues { get; init; }
    public KeyChange[] KeyChanges { get; init; } = [];
    public SampleSlice[] Slices { get; init; } = [];
    public int MineLayer { get; init; }
    public static ChartSamples Empty { get; } = new([], [], []);
}

// Lanes stay in judgement order even when their visual positions cross.
public sealed class PlayChart
{
    public const int MaxLanes = 16;
    public BmsLayout Bms { get; }
    public BmsHoldMode HoldMode { get; init; }
    public bool ChargeNotes => HoldMode != BmsHoldMode.Normal;
    private readonly Note[][] lanes;
    private readonly int[]? stackSizes;
    public bool HasStacks => stackSizes != null;
    public int MaxStackSize => stackSizes?.Max() ?? 0;
    internal int StackSize(int lane) => stackSizes?[lane] ?? 0;
    public int Keys => lanes.Length;
    public int Count { get; }
    internal int MineCount { get; }
    internal int NormalHolds { get; }
    public int EndMs { get; }
    public int StartMs { get; } = int.MaxValue;
    public ChartTiming Timing { get; }
    public ChartSamples Samples { get; }
    public Storyboard? Storyboard { get; init; }
    public int AudioLeadInMs { get; init; }
    // Shift from the source replay's origin into the decoded chart's timeline.
    public double ReplayOffsetMs { get; init; }
    public double DrainRate { get; }
    public double OverallDifficulty { get; }

    public PlayChart(int keys, IEnumerable<Note> notes, ChartTiming? timing = null,
        double drainRate = 5, double overallDifficulty = 5, ChartSamples? samples = null, bool allowStacks = false,
        BmsLayout bms = default, int minimumEndMs = 0)
    {
        Timing = timing ?? ChartTiming.Default;
        Samples = samples ?? ChartSamples.Empty;
        DrainRate = Math.Clamp(drainRate, 0, 10);
        OverallDifficulty = Math.Clamp(overallDifficulty, 0, 10);
        Bms = bms;
        if ((uint)minimumEndMs > 86_400_000) throw new InvalidDataException("谱面时长超出支持范围");
        EndMs = minimumEndMs;
        if (bms == default ? keys is not (4 or 7) :
            bms.Keys is not (4 or 5 or 7 or 9 or 10 or 14) || bms.Keys == 9 && bms.HasScratch || keys != bms.Lanes)
            throw new ArgumentOutOfRangeException(nameof(keys));
        var columns = Enumerable.Range(0, keys).Select(_ => new List<Note>()).ToArray();
        foreach (var note in notes)
        {
            if ((uint)note.Lane >= keys || (uint)note.ScrollGroup >= Timing.ScrollGroupCount ||
                note.StartMs < -1000 || note.EndMs < note.StartMs ||
                note.EndMs > 86_400_000 || ++Count > 250_000)
                throw new InvalidDataException("音符位置、时间或数量超出支持范围");
            columns[note.Lane].Add(note);
            if (note.Kind == NoteKind.Mine) MineCount++;
            if (note.Kind == NoteKind.Normal && note.IsHold) NormalHolds++;
            StartMs = Math.Min(StartMs, note.StartMs);
            EndMs = Math.Max(EndMs, note.EndMs);
        }
        if (Count == 0) throw new InvalidDataException("谱面没有音符");
        lanes = new Note[keys][];
        for (int i = 0; i < keys; i++)
        {
            var column = columns[i];
            // Keep file order for simultaneous heads, including their sample layers.
            lanes[i] = column.OrderBy(n => n.StartMs).ToArray();
            for (int j = 0; j < lanes[i].Length; j++)
            {
                int last = LastConnected(lanes[i], j, out _);
                if (last == j) continue;
                if (!allowStacks || last - j >= 4096)
                    throw new InvalidDataException($"第 {i + 1} 轨存在不支持的重叠音符");
                for (int k = j; k <= last; k++)
                    if (lanes[i][k].Kind != NoteKind.Normal)
                        throw new InvalidDataException("特殊音符不能与同轨音符重叠");
                stackSizes ??= new int[keys];
                stackSizes[i] = Math.Max(stackSizes[i], last - j + 1);
                j = last;
            }
        }
    }

    public ReadOnlySpan<Note> Lane(int lane) => lanes[lane];

    // Only simultaneous starts or strictly overlapping holds share a press.
    // A head on the exact tail is a separate action.
    internal static bool SharesPress(int start, int end, int next) => next == start || next < end;

    internal static int LastConnected(ReadOnlySpan<Note> lane, int first, out int end)
    {
        int last = first;
        end = lane[first].EndMs;
        while (last + 1 < lane.Length && SharesPress(lane[first].StartMs, end, lane[last + 1].StartMs))
            end = Math.Max(end, lane[++last].EndMs);
        return last;
    }
}
