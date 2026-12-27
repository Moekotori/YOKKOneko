using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Editing;

public readonly record struct DraftNote(int Lane, int Start, int End);
public sealed record DraftData(int Keys, string Title, string Artist, string Name, double Bpm, int Offset,
    DraftNote[] Notes, int Measure = 0, int Snap = 4);
public readonly record struct GridPage(double From, double To, int Rows, DraftNote[] Notes);

// One writer. Moving the authoring grid never rounds imported notes or stretches the song.
public sealed class ChartDraft
{
    private readonly List<DraftNote>[] lanes;
    private readonly record struct Change(DraftNote Note, bool Insert);
    private readonly List<Change> history = [];
    private int cursor;
    public int Keys => lanes.Length;
    public int Count { get; private set; }
    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";
    public string Name { get; private set; } = "";
    public double Bpm { get; private set; }
    public int Offset { get; private set; }
    public int Measure { get; private set; }
    public int Snap { get; private set; }
    public bool CanUndo => cursor > 0;
    public bool CanRedo => cursor < history.Count;
    public double BarMs => 240000d / Bpm;
    public double Start => Offset + BarMs * Measure;
    public int MaxMeasure => (int)Math.Floor((86400000 - Offset - BarMs) / BarMs);

    public ChartDraft(DraftData data)
    {
        if (data.Keys is not (4 or 7) || data.Notes is not { Length: <= 250000 })
            throw new InvalidDataException("issue.edit.invalid");
        lanes = Enumerable.Range(0, data.Keys).Select(_ => new List<DraftNote>()).ToArray();
        Configure(data.Title, data.Artist, data.Name, data.Bpm, data.Offset, data.Snap, data.Measure);
        foreach (var note in data.Notes.OrderBy(n => n.Start))
        {
            if ((uint)note.Lane >= Keys || note.Start < -1000 || note.End < note.Start || note.End > 86400000)
                throw new InvalidDataException("issue.edit.notes");
            var column = lanes[note.Lane];
            if (column.Count > 0 && (column[^1].End > note.Start || column[^1].Start == note.Start))
                throw new InvalidDataException("issue.edit.overlap");
            column.Add(note);
            Count++;
        }
    }

    public static ChartDraft FromChart(PlayChart chart, string title, string artist, string name)
    {
        var notes = new List<DraftNote>(chart.Count);
        for (int lane = 0; lane < chart.Keys; lane++)
            foreach (ref readonly var note in chart.Lane(lane))
                if (note.Kind != NoteKind.Mine) notes.Add(new(lane, note.StartMs, note.EndMs));
        int start = Math.Clamp(chart.StartMs, -1000, 3600000);
        return new(new(chart.Keys, title, artist, name, Math.Clamp(60000d / chart.Timing.PeriodAt(start), 10, 1000),
            start, notes.ToArray()));
    }

    private static string Clean(string? text, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var value = new string(text.Trim().Where(c => !char.IsControl(c) && c is not ('\u2028' or '\u2029')).Take(100).ToArray());
        return value.Length == 0 ? fallback : value;
    }

    public void Configure(string title, string artist, string name, double bpm, int offset, int snap, int measure)
    {
        if (!double.IsFinite(bpm) || bpm is < 10 or > 1000 || offset is < -1000 or > 3600000 ||
            snap is not (1 or 2 or 3 or 4 or 6 or 8)) throw new InvalidDataException("issue.edit.grid");
        Title = Clean(title, "Untitled");
        Artist = Clean(artist, "Unknown");
        Name = Clean(name, "Edit");
        Bpm = bpm;
        Offset = offset;
        Snap = snap;
        Measure = Math.Clamp(measure, 0, MaxMeasure);
    }

    public DraftData Capture() => new(Keys, Title, Artist, Name, Bpm, Offset,
        lanes.SelectMany(l => l).OrderBy(n => n.Start).ThenBy(n => n.Lane).ToArray(), Measure, Snap);

    private static int Find(List<DraftNote> lane, double time)
    {
        int left = 0, right = lane.Count;
        while (left < right)
        {
            int mid = (left + right) / 2;
            if (lane[mid].Start < time) left = mid + 1;
            else right = mid;
        }
        return left;
    }

    public GridPage Page()
    {
        var visible = new List<DraftNote>();
        foreach (var lane in lanes)
            for (int i = Math.Max(0, Find(lane, Start - .5) - 1); i < lane.Count && lane[i].Start < Start + BarMs - .5; i++)
                if (lane[i].End >= Start - .5) visible.Add(lane[i]);
        return new(Start, Start + BarMs, Snap * 4, visible.ToArray());
    }

    public int TimeAt(int row) => (int)Math.Round(Start + row * BarMs / (Snap * 4), MidpointRounding.AwayFromZero);

    // Tapping a visible note removes its exact source time, even when the new grid does not align.
    public bool Edit(int lane, int first, int last, bool erase = false)
    {
        if ((uint)lane >= Keys || first < 0 || first >= Snap * 4 || last < 0 || last > Snap * 4 * 33) return false;
        int at = TimeAt(Math.Min(first, last)), end = TimeAt(Math.Max(first, last));
        if (end > 86400000) return false;
        var column = lanes[lane];
        int index = Find(column, at);
        Change change;
        int target = index < column.Count && column[index].Start == at ? index :
            index > 0 && column[index - 1].End > at ? index - 1 : -1;
        if (target == -1 && (erase || first == last))
        {
            double margin = BarMs / (Snap * 8);
            if (index > 0 && at - column[index - 1].Start < margin) target = index - 1;
            if (index < column.Count && column[index].Start - at < margin &&
                (target < 0 || column[index].Start - at < at - column[target].Start)) target = index;
        }
        if (target >= 0 && (erase || first == last)) change = new(column[target], false);
        else
        {
            if (erase || target >= 0 || Count == 250000 || index < column.Count && column[index].Start < end) return false;
            change = new(new(lane, at, end), true);
        }
        if (CanRedo) history.RemoveRange(cursor, history.Count - cursor);
        if (history.Count == 256) { history.RemoveAt(0); cursor--; }
        history.Add(change);
        cursor++;
        Apply(change);
        return true;
    }

    public void Undo()
    {
        if (!CanUndo) return;
        var change = history[--cursor];
        Apply(change with { Insert = !change.Insert });
    }

    public void Redo() { if (CanRedo) Apply(history[cursor++]); }

    private void Apply(Change change)
    {
        var lane = lanes[change.Note.Lane];
        int at = Find(lane, change.Note.Start);
        if (change.Insert) { lane.Insert(at, change.Note); Count++; }
        else { lane.RemoveAt(at); Count--; }
    }
}
