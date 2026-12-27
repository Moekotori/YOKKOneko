using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Core.Play;

public enum NoteKind : byte { Normal, Roll, Lift, Mine }

public readonly record struct ChartBreak(int StartMs, int EndMs);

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
    // Sparse legacy charts can place the last note days away. Leave room for
    // adding two timestamps when computing the midpoint between notes.
    public const int MaxNoteTimeMs = int.MaxValue / 2;
    public BmsLayout Bms { get; }
    public BmsHoldMode HoldMode { get; init; }
    public bool ChargeNotes => HoldMode != BmsHoldMode.Normal;
    private Note[][] lanes;
    private readonly int[]? stackSizes;
    public bool HasStacks => stackSizes != null;
    public int MaxStackSize => stackSizes?.Max() ?? 0;
    internal int StackSize(int lane) => stackSizes?[lane] ?? 0;
    public int Keys => lanes.Length;
    public int Count { get; private set; }
    internal int MineCount { get; private set; }
    public bool HasMines => MineCount != 0;
    public int NormalHolds { get; }
    private readonly Lazy<HoldSpans>? spans;
    internal HoldSpans? HoldSpans => spans?.Value;
    public bool HasLongNotes => NormalHolds > 0;
    public int EndMs { get; }
    public int StartMs { get; } = int.MaxValue;
    public ChartTiming Timing { get; }
    public ChartBreak[] Breaks { get; init; } = [];
    public ScrollProfile ScrollProfile { get; internal init; }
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
        if ((uint)minimumEndMs > 86_400_000) throw new InvalidDataException("issue.chart.duration");
        EndMs = minimumEndMs;
        if (bms == default ? keys is not (4 or 6 or 7 or 8 or 10) :
            bms.Keys is not (4 or 5 or 7 or 9 or 10 or 14) || bms.Keys == 9 && bms.HasScratch || keys != bms.Lanes)
            throw new ArgumentOutOfRangeException(nameof(keys), "issue.chart.lanes");
        // Importers supply lists or arrays. Count lanes during validation so
        // each ordered lane needs just its final array. Buffer iterators once.
        List<Note>? buffered = notes is List<Note> or Note[] ? null : [];
        Span<int> counts = stackalloc int[keys];
        counts.Clear();
        var groupEnds = new int[Timing.ScrollGroupCount];
        Array.Fill(groupEnds, int.MinValue);
        foreach (var note in notes)
        {
            if ((uint)note.Lane >= keys || (uint)note.ScrollGroup >= Timing.ScrollGroupCount ||
                note.StartMs < -1000 || note.EndMs < note.StartMs ||
                note.EndMs > MaxNoteTimeMs || ++Count > 250_000)
                throw new InvalidDataException("issue.chart.limits");
            counts[note.Lane]++;
            buffered?.Add(note);
            groupEnds[note.ScrollGroup] = Math.Max(groupEnds[note.ScrollGroup], note.EndMs);
            if (note.Kind == NoteKind.Mine) MineCount++;
            if (note.Kind == NoteKind.Normal && note.IsHold) NormalHolds++;
            StartMs = Math.Min(StartMs, note.StartMs);
            EndMs = Math.Max(EndMs, note.EndMs);
        }
        if (HasLongNotes) spans = new(() => new HoldSpans(this));
        if (Count == 0) throw new InvalidDataException("issue.chart.empty");
        ScrollProfile = new(Timing, groupEnds, StartMs);
        lanes = new Note[keys][];
        for (int i = 0; i < keys; i++) lanes[i] = new Note[counts[i]];
        counts.Clear();
        foreach (var note in buffered ?? notes)
            lanes[note.Lane][counts[note.Lane]++] = note;
        for (int i = 0; i < keys; i++)
        {
            var column = lanes[i];
            for (int j = 1; j < column.Length; j++)
            {
                if (column[j].StartMs >= column[j - 1].StartMs) continue;
                // Sorting must preserve sample layers on simultaneous heads.
                lanes[i] = column.OrderBy(n => n.StartMs).ToArray();
                break;
            }
            for (int j = 0; j < lanes[i].Length; j++)
            {
                int last = LastConnected(lanes[i], j, out _);
                if (last == j) continue;
                if (!allowStacks || last - j >= 4096)
                    throw new InvalidDataException(Issue.With("issue.chart.overlap", $"{i + 1}"));
                for (int k = j; k <= last; k++)
                    if (lanes[i][k].Kind != NoteKind.Normal)
                        throw new InvalidDataException("issue.chart.special");
                stackSizes ??= new int[keys];
                stackSizes[i] = Math.Max(stackSizes[i], last - j + 1);
                j = last;
            }
        }
    }

    public ReadOnlySpan<Note> Lane(int lane) => lanes[lane];

    // Reuse immutable, already arranged columns after the loader has verified
    // the file again. Shared .osb cues and videos belong to the full load only.
    public PlayChart WithMediaFrom(PlayChart loaded) => new(this, loaded);

    private PlayChart(PlayChart arranged, PlayChart loaded)
    {
        if (arranged.Keys != loaded.Keys || arranged.Bms != loaded.Bms)
            throw new ArgumentException("issue.chart.layout", nameof(loaded));
        lanes = arranged.lanes;
        stackSizes = arranged.stackSizes;
        Count = arranged.Count;
        MineCount = arranged.MineCount;
        NormalHolds = arranged.NormalHolds;
        spans = arranged.spans;
        StartMs = arranged.StartMs;
        EndMs = arranged.EndMs;
        Bms = arranged.Bms;
        HoldMode = arranged.HoldMode;
        Timing = arranged.Timing;
        Breaks = loaded.Breaks;
        ScrollProfile = arranged.ScrollProfile;
        DrainRate = arranged.DrainRate;
        OverallDifficulty = arranged.OverallDifficulty;
        Storyboard = loaded.Storyboard;
        AudioLeadInMs = loaded.AudioLeadInMs;
        ReplayOffsetMs = loaded.ReplayOffsetMs;
        // BMS invisible key changes follow the transformed lane order.
        Samples = loaded.Samples with { KeyChanges = arranged.Samples.KeyChanges };
    }

    // Filtering cannot change stacks (special notes never overlap). Share the immutable
    // timing, samples and untouched lanes, including the original playback bounds.
    public PlayChart ForJudgement(JudgementProfile? profile)
    {
        if (!HasMines || profile is not { MinesEnabled: false }) return this;
        var copy = (PlayChart)MemberwiseClone();
        copy.lanes = (Note[][])lanes.Clone();
        for (int i = 0; i < Keys; i++)
            if (Array.Exists(lanes[i], static n => n.Kind == NoteKind.Mine))
                copy.lanes[i] = Array.FindAll(lanes[i], static n => n.Kind != NoteKind.Mine);
        copy.Count -= MineCount;
        copy.MineCount = 0;
        return copy;
    }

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
