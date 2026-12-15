using System.Globalization;

namespace YokkoNeko.Import;

internal sealed class BmsDocument
{
    // Keep two-character IDs inline instead of allocating a string per note.
    internal readonly record struct Event(double Fraction, int Measure, int Channel, int Id, int Order)
    {
        public string Code => string.Create(2, Id, static (s, id) =>
        {
            s[0] = (char)(id >> 8);
            s[1] = (char)(id & 255);
        });
    }

    public static int Pack(ReadOnlySpan<char> id) =>
        id.Length != 2 ? -1 : (char.ToUpperInvariant(id[0]) << 8) | char.ToUpperInvariant(id[1]);

    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<int, double> Measures { get; } = new();
    public List<Event> Events { get; } = new();

    public BmsDocument(ReadOnlySpan<char> text, CancellationToken token)
    {
        var branches = new Stack<(bool Parent, bool Matched)>();
        var choices = new Stack<int>();
        bool active = true;
        foreach (var raw in text.EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            var line = raw.Trim();
            if (line.Length < 2 || line[0] != '#') continue;
            if (line.Length > 6 && line[6] == ':')
            {
                if (active) ParseChannel(line, token);
                continue;
            }

            int split = line.IndexOfAny(' ', '\t');
            string key = line[1..(split < 0 ? line.Length : split)].ToString().ToUpperInvariant();
            string value = split < 0 ? "" : line[split..].Trim().ToString();
            int.TryParse(value, out int n);
            switch (key)
            {
                // Keep scans repeatable, including nested branches.
                case "RANDOM": choices.Push(1); break;
                case "SETRANDOM": choices.Push(n); break;
                case "ENDRANDOM": choices.TryPop(out _); break;
                case "IF":
                    bool selected = choices.TryPeek(out var choice) && n == choice;
                    branches.Push((active, selected));
                    active &= selected;
                    break;
                case "ELSEIF" or "ELSE" when branches.TryPop(out var branch):
                    bool match = key == "ELSE" || choices.TryPeek(out int target) && n == target;
                    active = branch.Parent && !branch.Matched && match;
                    branches.Push((branch.Parent, branch.Matched || match));
                    break;
                case "ENDIF" when branches.TryPop(out var parent): active = parent.Parent; break;
                default:
                    if (active && value.Length > 0) Headers[key] = value.Trim('"');
                    break;
            }
        }

        Events.Sort(static (a, b) =>
        {
            int order = a.Measure.CompareTo(b.Measure);
            if (order == 0) order = a.Fraction.CompareTo(b.Fraction);
            // STOP applies after the notes and BPM changes at the same beat.
            if (order == 0) order = (a.Channel == 9).CompareTo(b.Channel == 9);
            return order == 0 ? a.Order.CompareTo(b.Order) : order;
        });
    }

    private void ParseChannel(ReadOnlySpan<char> line, CancellationToken token)
    {
        if (!int.TryParse(line.Slice(1, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int measure) ||
            !int.TryParse(line.Slice(4, 2), out int channel)) return;
        var data = line[7..].Trim();
        if (channel == 2)
        {
            double length = ChartReader.Number(data);
            if (length > 0) Measures[measure] = 4 * length;
            return;
        }
        if (channel is not (1 or 3 or 8 or 9) &&
            (channel / 10 is not (1 or 2 or 5 or 6) || channel % 10 is 0 or 7)) return;

        for (int pos = 0; pos + 1 < data.Length; pos += 2)
        {
            if ((pos & 4095) == 0) token.ThrowIfCancellationRequested();
            var id = data.Slice(pos, 2);
            if (id.SequenceEqual("00")) continue;
            if (!char.IsAsciiLetterOrDigit(id[0]) || !char.IsAsciiLetterOrDigit(id[1])) break;
            if (Events.Count >= 250_000) throw new InvalidDataException("Too many BMS events.");
            Events.Add(new Event((double)pos / data.Length, measure, channel, Pack(id), Events.Count));
        }
    }
}
