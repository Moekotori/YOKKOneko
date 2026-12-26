using System.Numerics;
using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public readonly record struct PatternRow(uint Mask, float Seconds);

// Each set bit represents one physical key head. Keep all seven keys here even if
// a particular external calculator supports only a subset of them.
public sealed class PatternRows
{
    private readonly BmsLayout layout;
    private readonly PatternRow[] buffer;
    private double origin;
    private int count, notes, holds, centre;

    public int Keys { get; }
    public float Rate { get; }
    public ReadOnlySpan<PatternRow> Rows => buffer.AsSpan(0, count);
    public double HoldRatio => notes == 0 ? 0 : (double)holds / notes;
    public double CentreRatio => notes == 0 ? 0 : (double)centre / notes;

    internal PatternRows(PlayChart chart, ManiaModSet mods)
    {
        layout = chart.Bms;
        Keys = layout == default ? chart.Keys : layout.Keys;
        // Ramps already use the integrated preview clock. Fixed rates go to MinaCalc unchanged.
        Rate = mods.HasTimeRamp ? 1 : (float)mods.PlaybackRate;
        buffer = new PatternRow[chart.Count];
    }

    internal void Add(ReadOnlySpan<Note> row, double milliseconds)
    {
        uint mask = 0, longKeys = 0;
        foreach (var note in row)
        {
            if (note.Kind == NoteKind.Lift || layout.IsScratch(note.Lane)) continue;
            uint bit = 1u << (layout.Manual ? note.Lane - layout.FirstKey : note.Lane);
            mask |= bit;
            if (note.IsHold) longKeys |= bit;
        }
        if (mask == 0) return;
        if (count == 0) origin = milliseconds;
        buffer[count++] = new(mask, (float)((milliseconds - origin) / 1000));
        notes += BitOperations.PopCount(mask);
        holds += BitOperations.PopCount(longKeys);
        if (Keys == 7 && (mask & 8) != 0) centre++;
    }
}
