using System.Numerics;
using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public readonly record struct PatternRow(uint Mask, float Seconds);

// Each set bit represents one physical key head, including the shared 7K thumb.
public sealed class PatternRows
{
    private readonly BmsLayout layout;
    private readonly PatternRow[] buffer;
    private double origin;
    private int count, notes, holds;

    public int Keys { get; }
    public float Rate { get; private set; }
    public int FirstHeadMs { get; private set; }
    public ReadOnlySpan<PatternRow> Rows => buffer.AsSpan(0, count);
    internal List<Note>? SevenKeyNotes { get; private set; }
    internal int NormalHolds { get; private set; }
    public double HoldRatio => notes == 0 ? 0 : (double)holds / notes;

    // Only used on finished, fixed-rate rows. Share the immutable head data
    // while scanning a rate range instead of rebuilding the chart at every step.
    public PatternRows AtRate(double rate)
    {
        if (rate is not (>= ManiaModSet.MinimumFixedRate and <= ManiaModSet.MaximumFixedRate))
            throw new ArgumentOutOfRangeException(nameof(rate));
        if (Rate == (float)rate) return this;
        var view = (PatternRows)MemberwiseClone();
        view.Rate = (float)rate;
        return view;
    }

    internal PatternRows(PlayChart chart, ManiaModSet mods)
    {
        layout = chart.Bms;
        Keys = layout == default ? chart.Keys : layout.Keys;
        // Ramps already use the integrated preview clock. Fixed rates go to MinaCalc unchanged.
        Rate = mods.HasTimeRamp ? 1 : (float)mods.PlaybackRate;
        buffer = new PatternRow[chart.Count];
    }

    private bool IsHead(in Note note) => note.Kind != NoteKind.Lift && !layout.IsScratch(note.Lane);

    // The columns are already sorted. Fixed-rate pattern queries need neither
    // star statistics nor a full copy and sort of every note. Without stacks
    // there can be at most one head per lane at a given timestamp.
    internal void ReadFixed(PlayChart chart, CancellationToken token)
    {
        Span<int> cursor = stackalloc int[chart.Keys];
        cursor.Clear();
        Span<Note> row = stackalloc Note[chart.Keys];
        if (Keys == 7) SevenKeyNotes = new(chart.Count);
        int at = chart.StartMs;
        while (at != int.MaxValue)
        {
            token.ThrowIfCancellationRequested();
            int width = 0, next = int.MaxValue;
            for (int i = 0; i < cursor.Length; i++)
            {
                var lane = chart.Lane(i);
                int pos = cursor[i];
                if (pos == lane.Length) continue;
                if (lane[pos].StartMs == at)
                {
                    ref readonly var note = ref lane[pos];
                    if (note.Kind != NoteKind.Mine && IsHead(note))
                    {
                        row[width++] = note;
                        SevenKeyNotes?.Add(note);
                    }
                    cursor[i] = ++pos;
                    if (pos == lane.Length) continue;
                }
                next = Math.Min(next, lane[pos].StartMs);
            }
            if (width != 0) Add(row[..width], at);
            at = next;
        }
    }

    internal void Add(ReadOnlySpan<Note> row, double milliseconds)
    {
        uint mask = 0, longKeys = 0, normalHolds = 0;
        foreach (var note in row)
        {
            if (!IsHead(note)) continue;
            uint bit = 1u << (layout.Manual ? note.Lane - layout.FirstKey : note.Lane);
            mask |= bit;
            if (!note.IsHold) continue;
            longKeys |= bit;
            if (note.Kind == NoteKind.Normal) normalHolds |= bit;
        }
        if (mask == 0) return;
        if (count == 0)
        {
            origin = milliseconds;
            FirstHeadMs = row[0].StartMs;
        }
        buffer[count++] = new(mask, (float)((milliseconds - origin) / 1000));
        notes += BitOperations.PopCount(mask);
        holds += BitOperations.PopCount(longKeys);
        NormalHolds += BitOperations.PopCount(normalHolds);
    }

    // After star calculation, reuse its sorted list for 7K instead of copying
    // the chart. Only special objects and stacked heads require compaction.
    internal void TakeOrderedNotes(List<Note> ordered)
    {
        if (Keys != 7) return;
        SevenKeyNotes = ordered;
        if (ordered.Count == notes) return;
        int write = 0;
        for (int i = 0; i < ordered.Count; i++)
        {
            var note = ordered[i];
            if (!IsHead(note)) continue;
            if (write > 0 && ordered[write - 1].StartMs == note.StartMs && ordered[write - 1].Lane == note.Lane)
            {
                if (note.EndMs > ordered[write - 1].EndMs) ordered[write - 1] = note;
            }
            else ordered[write++] = note;
        }
        ordered.RemoveRange(write, ordered.Count - write);
    }
}
