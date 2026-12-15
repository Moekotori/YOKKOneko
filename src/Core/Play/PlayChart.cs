namespace YokkoNeko.Core.Play;

public readonly record struct Note(int Lane, int StartMs, int EndMs)
{
    public byte BeatColor { get; init; }
    public HitSample Sample { get; init; }
    public bool IsHold => EndMs > StartMs;
}

public readonly record struct HitSample(byte Flags, byte Normal, byte Addition, byte Volume);

// Notes never overlap within one lane. The judgement cursor is also the first visible candidate.
public sealed class PlayChart
{
    private readonly Note[][] lanes;
    public int Keys => lanes.Length;
    public int Count { get; }
    public int EndMs { get; }
    public int StartMs { get; } = int.MaxValue;
    public ChartTiming Timing { get; }
    public double DrainRate { get; }
    public double OverallDifficulty { get; }

    public PlayChart(int keys, IEnumerable<Note> notes, ChartTiming? timing = null,
        double drainRate = 5, double overallDifficulty = 5)
    {
        Timing = timing ?? ChartTiming.Default;
        DrainRate = Math.Clamp(drainRate, 0, 10);
        OverallDifficulty = Math.Clamp(overallDifficulty, 0, 10);
        if (keys is not (4 or 7)) throw new ArgumentOutOfRangeException(nameof(keys));
        var columns = Enumerable.Range(0, keys).Select(_ => new List<Note>()).ToArray();
        foreach (var note in notes)
        {
            if ((uint)note.Lane >= keys || note.StartMs < -1000 || note.EndMs < note.StartMs ||
                note.EndMs > 86_400_000 || ++Count > 250_000)
                throw new InvalidDataException("音符位置、时间或数量超出支持范围");
            columns[note.Lane].Add(note);
            StartMs = Math.Min(StartMs, note.StartMs);
            EndMs = Math.Max(EndMs, note.EndMs);
        }
        if (Count == 0) throw new InvalidDataException("谱面没有音符");
        lanes = new Note[keys][];
        for (int i = 0; i < keys; i++)
        {
            var column = columns[i];
            column.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
            for (int j = 1; j < column.Count; j++)
                if (column[j].StartMs < column[j - 1].EndMs || column[j].StartMs == column[j - 1].StartMs)
                    throw new InvalidDataException($"第 {i + 1} 轨存在重叠音符");
            lanes[i] = column.ToArray();
        }
    }

    public ReadOnlySpan<Note> Lane(int lane) => lanes[lane];
}
