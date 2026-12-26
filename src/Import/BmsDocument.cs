using System.Globalization;

namespace YokkoNeko.Import;

internal sealed class BmsDocument
{
    internal readonly record struct Event(int Measure, double Fraction, double Next, int Channel, int Id, int Order);
    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<int, double> Measures { get; } = new();
    public List<Event> Events { get; } = [];
    private readonly Dictionary<(string, int), string> definitions = [];
    private int radix = 36;

    public int Pack(ReadOnlySpan<char> id) => id.Length != 2 ? -1 : radix == 62
        ? (id[0] << 8) | id[1] : (char.ToUpperInvariant(id[0]) << 8) | char.ToUpperInvariant(id[1]);

    public string? Lookup(string name, int id) => definitions.GetValueOrDefault((name, id));

    public byte MineDamage(int id)
    {
        static int Digit(int c) => c <= '9' ? c - '0' : c <= 'Z' ? c - 'A' + 10 : c - 'a' + 36;
        return (byte)Math.Min(200, Digit(id >> 8) * radix + Digit(id & 255));
    }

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
            if (line.Length > 6 && line[6] == ':' && char.IsAsciiDigit(line[1]))
            {
                if (active) ParseChannel(line, token);
                continue;
            }

            int split = line.IndexOfAny(' ', '\t');
            var command = line[1..(split < 0 ? line.Length : split)];
            string key = command.ToString().ToUpperInvariant();
            string value = split < 0 ? "" : line[split..].Trim().ToString().Trim('"');
            int.TryParse(value, out int n);
            switch (key)
            {
                // Keep scans and local replays repeatable, including nested branches.
                case "RANDOM" or "RONDAM": choices.Push(1); break;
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
                case "ENDIF" or "END" when branches.TryPop(out var parent): active = parent.Parent; break;
                case "BASE" when active: radix = n is 16 or 62 ? n : 36; break;
                default:
                    if (!active || value.Length == 0) break;
                    if (key.Length >= 5 && key[..^2] is "WAV" or "BPM" or "EXBPM" or "STOP" or "SCROLL" or "BMP")
                        definitions[(key[..^2], Pack(command[^2..]))] = value;
                    else Headers[key] = value;
                    break;
            }
        }

        Events.Sort(static (a, b) =>
        {
            int order = a.Measure.CompareTo(b.Measure);
            if (order == 0) order = a.Fraction.CompareTo(b.Fraction);
            if (order == 0) order = a.Channel.CompareTo(b.Channel);
            return order == 0 ? a.Order.CompareTo(b.Order) : order;
        });
        // Repeated lines overlay non-zero cells at equal rational positions. Only BGM stacks.
        int count = 0;
        for (int i = 0; i < Events.Count; i++)
        {
            var cell = Events[i];
            if (cell.Channel != 1 && count > 0)
            {
                var last = Events[count - 1];
                if (last.Measure == cell.Measure && last.Fraction == cell.Fraction && last.Channel == cell.Channel)
                    count--;
            }
            Events[count++] = cell;
        }
        Events.RemoveRange(count, Events.Count - count);
    }

    // Numeric channels keep their decimal spelling. 101-119 are landmines, 120 is SC.
    public const int Scroll = 120;
    private void ParseChannel(ReadOnlySpan<char> line, CancellationToken token)
    {
        if (!int.TryParse(line.Slice(1, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int measure)) return;
        int channel;
        if (line.Slice(4, 2).Equals("SC", StringComparison.OrdinalIgnoreCase)) channel = Scroll;
        else if (char.ToUpperInvariant(line[4]) is 'D' or 'E' && char.IsAsciiDigit(line[5]))
            channel = (char.ToUpperInvariant(line[4]) == 'D' ? 100 : 110) + line[5] - '0';
        else if (!int.TryParse(line.Slice(4, 2), NumberStyles.None, CultureInfo.InvariantCulture, out channel)) return;
        var data = line[7..].Trim();
        int comment = data.IndexOfAny(' ', '\t', ';');
        if (comment >= 0) data = data[..comment];
        if (channel == 2)
        {
            double length = ChartReader.Number(data);
            if (length > 0) Measures[measure] = 4 * length;
            return;
        }
        if (channel is not (1 or 3 or 4 or 6 or 7 or 8 or 9 or Scroll) &&
            (channel / 10 is not (1 or 2 or 3 or 4 or 5 or 6 or 10 or 11) || channel % 10 is 0 or 7)) return;

        if (data.Length % 2 != 0) throw new InvalidDataException("BMS 通道数据长度必须为偶数");
        for (int pos = 0; pos < data.Length; pos += 2)
        {
            if ((pos & 4095) == 0) token.ThrowIfCancellationRequested();
            var id = data.Slice(pos, 2);
            if (id.SequenceEqual("00")) continue;
            if (!char.IsAsciiLetterOrDigit(id[0]) || !char.IsAsciiLetterOrDigit(id[1]))
                throw new InvalidDataException("BMS 物件编号无效");
            if (Events.Count >= 250_000) throw new InvalidDataException("Too many BMS events.");
            Events.Add(new(measure, (double)pos / data.Length, (double)(pos + 2) / data.Length,
                channel, Pack(id), Events.Count));
        }
    }
}
