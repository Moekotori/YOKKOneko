using System.Globalization;

namespace YokkoNeko.Import;

internal sealed class BmsDocument
{
    internal readonly record struct Event(int Measure, double Fraction, double Next, int Channel, int Id, int Order);
    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<int, double> Measures { get; } = new();
    public List<Event> Events { get; } = [];
    private readonly Dictionary<(string, int), string> definitions = [];
    private readonly bool visuals;
    private const int MaxEvents = 250_000;
    private int visualEvents;
    private int radix = 36;

    public int Pack(ReadOnlySpan<char> id) => id.Length != 2 ? -1 : radix == 62
        ? (id[0] << 8) | id[1] : (char.ToUpperInvariant(id[0]) << 8) | char.ToUpperInvariant(id[1]);

    public string? Lookup(string name, int id) => definitions.GetValueOrDefault((name, id));

    public byte MineDamage(int id)
    {
        static int Digit(int c) => c <= '9' ? c - '0' : c <= 'Z' ? c - 'A' + 10 : c - 'a' + 36;
        return (byte)Math.Min(200, Digit(id >> 8) * radix + Digit(id & 255));
    }

    public BmsDocument(ReadOnlySpan<char> text, CancellationToken token, bool pms, bool visuals)
    {
        this.visuals = visuals;
        var branches = new BmsBranches();
        foreach (var raw in text.EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            var line = raw.Trim();
            // Bemuse extension lines hide non-numeric channels from older readers.
            if (line.Length > 5 && line.StartsWith("#EXT", StringComparison.OrdinalIgnoreCase) && char.IsWhiteSpace(line[4]))
            {
                var extension = line[5..].TrimStart();
                if (extension.Length > 6 && extension[0] == '#' && extension[6] == ':' &&
                    ScrollChannel(extension.Slice(4, 2)) != 0) line = extension;
            }
            if (line.Length < 2 || line[0] != '#') continue;
            if (line.Length > 6 && line[6] == ':' && char.IsAsciiDigit(line[1]))
            {
                if (branches.Active) ParseChannel(line, token, pms);
                continue;
            }

            int split = line.IndexOfAny(' ', '\t', '\u3000');
            var command = line[1..(split < 0 ? line.Length : split)];
            string key = command.ToString().ToUpperInvariant();
            string value = split < 0 ? "" : line[split..].Trim().ToString().Trim('"');
            if (branches.Consume(key, value) || !branches.Active || value.Length == 0) continue;
            switch (key)
            {
                case "BASE": radix = value switch { "16" => 16, "62" => 62, _ => 36 }; break;
                case "STP": ParseStop(value); break;
                case "RANK" or "DEFEXRANK":
                    Headers.Remove(key == "RANK" ? "DEFEXRANK" : "RANK");
                    Headers[key] = value;
                    break;
                default:
                    if (key.Length >= 5 && key[..^2] is "BMP" or "EXBMP" or "BGA" or "@BGA" or "ARGB" or "SEEK" or "SWBGA")
                    {
                        if (visuals) definitions[(key[..^2], Pack(command[^2..]))] = value;
                    }
                    else if (key.Length >= 5 && key[..^2] is "WAV" or "BPM" or "EXBPM" or "STOP" or "SCROLL" or "SPEED")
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
        // Repeated lines overlay non-zero cells. BGM and millisecond stops stack.
        int count = 0;
        for (int i = 0; i < Events.Count; i++)
        {
            var cell = Events[i];
            if (cell.Channel is not (1 or MillisecondStop or BmsBga.KeyChannel) && count > 0)
            {
                var last = Events[count - 1];
                if (last.Measure == cell.Measure && last.Fraction == cell.Fraction && last.Channel == cell.Channel)
                    count--;
            }
            Events[count++] = cell;
        }
        Events.RemoveRange(count, Events.Count - count);
    }

    // Numeric channels keep their decimal spelling. 101-119 are landmines.
    public const int Scroll = 120;
    public const int MillisecondStop = 130;
    public const int Speed = 132;

    private static int ScrollChannel(ReadOnlySpan<char> channel) =>
        channel.Equals("SC", StringComparison.OrdinalIgnoreCase) ? Scroll :
        channel.Equals("SP", StringComparison.OrdinalIgnoreCase) ? Speed : 0;

    private void ParseStop(ReadOnlySpan<char> value)
    {
        // bemaniaDX #STP mmm.fff ms uses thousandths of the actual measure length.
        int gap = value.IndexOfAny(' ', '\t', '\u3000');
        if (gap is not (3 or 7) || !int.TryParse(value[..3], NumberStyles.None, CultureInfo.InvariantCulture,
                out int measure)) return;
        int part = 0;
        if (gap == 7 && (value[3] != '.' || !int.TryParse(value[4..7], NumberStyles.None,
                CultureInfo.InvariantCulture, out part))) return;
        var duration = value[gap..].TrimStart();
        int digits = 0;
        while (digits < duration.Length && char.IsAsciiDigit(duration[digits])) digits++;
        if (!int.TryParse(duration[..digits], NumberStyles.None, CultureInfo.InvariantCulture, out int ms) || ms <= 0) return;
        if (Events.Count - visualEvents >= MaxEvents) throw new InvalidDataException("issue.bms.events");
        Events.Add(new(measure, part / 1000d, part / 1000d, MillisecondStop, ms, Events.Count));
    }

    private void ParseChannel(ReadOnlySpan<char> line, CancellationToken token, bool pms)
    {
        if (!int.TryParse(line.Slice(1, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int measure)) return;
        int channel;
        if (BmsBga.ExtendedChannel(line[4], line[5]) is > 0 and var extended) channel = extended;
        else if (ScrollChannel(line.Slice(4, 2)) is > 0 and var scroll) channel = scroll;
        else if (char.ToUpperInvariant(line[4]) is 'D' or 'E' && char.IsAsciiDigit(line[5]))
            channel = (char.ToUpperInvariant(line[4]) == 'D' ? 100 : 110) + line[5] - '0';
        else if (!int.TryParse(line.Slice(4, 2), NumberStyles.None, CultureInfo.InvariantCulture, out channel)) return;
        var data = line[7..].Trim();
        int comment = data.IndexOfAny(" \t;\u3000");
        if (comment >= 0) data = data[..comment];
        if (channel == 2)
        {
            double length = ChartReader.Number(data);
            if (length > 0) Measures[measure] = 4 * length;
            return;
        }
        bool visual = BmsBga.IsChannel(channel);
        if (visual && !visuals) return;
        if (!visual && channel is not (1 or 3 or 8 or 9 or Scroll or Speed) &&
            (channel / 10 is not (1 or 2 or 3 or 4 or 5 or 6 or 10 or 11) ||
             channel % 10 == 0 || !pms && channel % 10 == 7)) return;

        if (data.Length % 2 != 0)
        {
            if (visual) return;
            throw new InvalidDataException("issue.bms.channel");
        }
        for (int pos = 0; pos < data.Length; pos += 2)
        {
            if ((pos & 4095) == 0) token.ThrowIfCancellationRequested();
            var id = data.Slice(pos, 2);
            if (id.SequenceEqual("00")) continue;
            if (!char.IsAsciiLetterOrDigit(id[0]) || !char.IsAsciiLetterOrDigit(id[1]))
            {
                if (visual) continue;
                throw new InvalidDataException("issue.bms.object");
            }
            // Optional animation cannot consume the gameplay budget and make
            // a chart that passed the library scan fail only when BGA is on.
            if (visual)
            {
                if (visualEvents >= MaxEvents) return;
                visualEvents++;
            }
            else if (Events.Count - visualEvents >= MaxEvents) throw new InvalidDataException("issue.bms.events");
            Events.Add(new(measure, (double)pos / data.Length, (double)(pos + 2) / data.Length,
                channel, Pack(id), Events.Count));
        }
    }
}
