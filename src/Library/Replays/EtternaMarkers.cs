using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Replays;

// InputData groups hold failures, mine hits and missed heads after the physical inputs.
internal sealed class EtternaMarkers(PlayChart chart)
{
    private readonly HashSet<(int Lane, int Row)> hits = [];
    private readonly List<(int Row, int Lane, int Subtype)> drops = [];
    private readonly List<(int Row, int Lane)> mines = [];

    public static int Type(Note note) => note.IsHold ? 2 : note.Kind == NoteKind.Lift ? 5 : 1;
    public static int Subtype(Note note) => note.Kind == NoteKind.Roll ? 1 : 0;
    private int Row(double ms) => (int)Math.Round(chart.Timing.EffectBeat(ms) * 48);

    public int Hit(Note note)
    {
        int row = Row(note.SourceStartMs);
        hits.Add((note.Lane, row));
        return row;
    }

    public void Drop(Note note, double at) => drops.Add((Row(at), note.Lane, Subtype(note)));
    public void Mine(Note note) => mines.Add((Row(note.SourceStartMs), note.Lane));

    public void Write(Action<FormattableString> line)
    {
        var misses = new List<(int Lane, int Row, int Type, int Subtype)>();
        for (int lane = 0; lane < chart.Keys; lane++)
            foreach (ref readonly var note in chart.Lane(lane))
            {
                if (note.Kind == NoteKind.Mine) continue;
                int row = Row(note.SourceStartMs);
                if (hits.Contains((lane, row))) continue;
                misses.Add((lane, row, Type(note), Subtype(note)));
                // A missed head never started a sustain. Etterna places its H marker at the tail.
                if (note.IsHold) Drop(note, note.SourceEndMs);
            }

        drops.Sort();
        mines.Sort();
        foreach (var drop in drops)
        {
            if (drop.Subtype == 0) line($"H {drop.Row} {drop.Lane}");
            else line($"H {drop.Row} {drop.Lane} {drop.Subtype}");
        }
        foreach (var mine in mines) line($"M {mine.Row} {mine.Lane}");
        foreach (var miss in misses) line($"X {miss.Lane} {miss.Row} {miss.Type} {miss.Subtype}");
    }
}
