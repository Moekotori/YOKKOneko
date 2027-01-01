using YokkoNeko.Core;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

// Consume YAML events without deserializing arbitrary tagged objects.
// The writer omits zero-valued fields and may put a sequence at the same indent as its key.
internal sealed class QuaverDocument
{
    internal sealed class Group
    {
        public double Initial;
        public readonly List<ScrollChange> Velocities = [];
        public readonly List<ScrollFactor> Factors = [];
    }

    internal readonly record struct Sound(int Sample, int Volume);
    internal readonly record struct Hit(double Start, double End, int Lane, bool Mine, byte Flags,
        string? Group, List<Sound>? Sounds);
    internal readonly record struct Tempo(double At, double Bpm, int Meter, bool Hidden);

    public readonly Dictionary<string, string> Fields = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<Tempo> Tempos = [];
    public readonly List<Hit> Hits = [];
    public readonly Group Default = new();
    public readonly Dictionary<string, Group> Groups = new(StringComparer.Ordinal);
    public readonly List<string?> Samples = [];
    public readonly List<(double At, Sound Sound)> Effects = [];
    private readonly QuaverScrollReader scroll = new();
    private int records;

    public static QuaverDocument Parse(string text, bool playing, CancellationToken token)
    {
        var doc = new QuaverDocument();
        try
        {
            using var input = new StringReader(text);
            IParser parser = new Parser(input);
            parser.Consume<StreamStart>();
            parser.Consume<DocumentStart>();
            parser.Consume<MappingStart>();
            while (!parser.TryConsume<MappingEnd>(out _))
            {
                token.ThrowIfCancellationRequested();
                string key = parser.Consume<Scalar>().Value;
                switch (key)
                {
                    case "TimingPoints" or "HitObjects" or "CustomAudioSamples" or "SoundEffects":
                        doc.Sequence(parser, key, playing, token);
                        break;
                    case "SliderVelocities" or "ScrollVelocities" or "ScrollSpeedFactors":
                        doc.scroll.ReadList(parser, key, doc.Default, playing, ref doc.records, token);
                        break;
                    case "InitialScrollVelocity" when playing:
                        doc.Default.Initial = doc.scroll.Number(parser, true);
                        break;
                    case "TimingGroups" when playing && parser.Accept<MappingStart>(out _):
                        doc.scroll.ReadGroups(parser, doc.Groups, ref doc.records, token);
                        break;
                    default:
                        if (parser.TryConsume<Scalar>(out var value))
                        {
                            if (value.Style == ScalarStyle.Plain && value.Value is "~" or "null") break;
                            if (!string.IsNullOrWhiteSpace(value.Value)) doc.Fields[key] = value.Value.Trim();
                        }
                        else parser.SkipThisAndNestedEvents();
                        break;
                }
            }
            parser.Consume<DocumentEnd>();
            parser.Consume<StreamEnd>();
        }
        catch (YamlException ex) { throw new InvalidDataException(Issue.With("issue.quaver.yaml", $"{ex.Start.Line}"), ex); }
        return doc;
    }

    private void Sequence(IParser p, string section, bool playing, CancellationToken token)
    {
        if (p.TryConsume<Scalar>(out var empty))
        {
            if (empty.Value is "" or "null" or "~") return;
            throw new InvalidDataException(Issue.With("issue.quaver.list", section));
        }
        p.Consume<SequenceStart>();
        while (!p.TryConsume<SequenceEnd>(out _))
        {
            token.ThrowIfCancellationRequested();
            if (++records > 750_000) throw new InvalidDataException("issue.quaver.events");
            double start = 0, end = 0, bpm = 0;
            int lane = 0, meter = 4, sample = 0, volume = 100;
            string? id = null, path = null;
            bool mine = false, hidden = false;
            byte flags = 0;
            List<Sound>? sounds = null;
            p.Consume<MappingStart>();
            while (!p.TryConsume<MappingEnd>(out _))
            {
                string key = p.Consume<Scalar>().Value;
                if (key == "TimingGroup" && playing && section == "HitObjects")
                {
                    id = scroll.GroupName(p);
                    continue;
                }
                if (key == "KeySounds" && playing && p.TryConsume<SequenceStart>(out _))
                {
                    sounds = [];
                    while (!p.TryConsume<SequenceEnd>(out _))
                    {
                        if (sounds.Count >= 32) throw new InvalidDataException("issue.quaver.samples");
                        sounds.Add(ReadSound(p));
                    }
                    continue;
                }
                if (!p.TryConsume<Scalar>(out var field)) { p.SkipThisAndNestedEvents(); continue; }
                string value = field.Value;
                switch (key)
                {
                    case "StartTime":
                        // Some maps use NaN timing lines as placeholders. They have
                        // no position and must not enter a sorted tempo timeline.
                        start = section == "TimingPoints" && value.Equals(".nan", StringComparison.OrdinalIgnoreCase)
                            ? double.NaN : ChartReader.Number(value);
                        break;
                    case "EndTime": end = ChartReader.Number(value); break;
                    case "Bpm" or "BPM":
                        bpm = value.ToLowerInvariant() switch
                        {
                            ".inf" or "+.inf" => double.PositiveInfinity, "-.inf" => double.NegativeInfinity,
                            _ => (float)ChartReader.Number(value)
                        };
                        break;
                    case "TimeSignature" or "Signature":
                        if (value == "Triple") meter = 3;
                        else int.TryParse(value.Split('/', '|')[0], out meter);
                        break;
                    case "Hidden": hidden = True(value); break;
                    case "Lane": lane = Integer(value); break;
                    case "Type": mine = value == "1" || value.Equals("Mine", StringComparison.OrdinalIgnoreCase); break;
                    case "HitSound": flags = Flags(value); break;
                    case "Path": path = value; break;
                    case "Sample": sample = Integer(value); break;
                    case "Volume": volume = Integer(value); break;
                }
            }
            if (Math.Abs(start) > 100_000_000) throw new InvalidDataException("issue.quaver.timing");
            if (section != "HitObjects") start = (float)start;
            switch (section)
            {
                case "TimingPoints": Tempos.Add(new(start, bpm, meter > 0 ? meter : 4, hidden)); break;
                case "HitObjects": Hits.Add(new(start, end, lane, mine, flags, id, sounds)); break;
                case "CustomAudioSamples" when playing: Samples.Add(path); break;
                case "SoundEffects" when playing: Effects.Add((start, new(sample, volume))); break;
            }
        }
    }

    private static Sound ReadSound(IParser p)
    {
        int sample = 0, volume = 100;
        p.Consume<MappingStart>();
        while (!p.TryConsume<MappingEnd>(out _))
        {
            switch (p.Consume<Scalar>().Value)
            {
                case "Sample": sample = Integer(p.Consume<Scalar>().Value); break;
                case "Volume": volume = Integer(p.Consume<Scalar>().Value); break;
                default: p.SkipThisAndNestedEvents(); break;
            }
        }
        return new(sample, volume);
    }

    private static byte Flags(string value)
    {
        if (byte.TryParse(value, out byte bits)) return bits;
        foreach (var name in value.Split([',', '|'], StringSplitOptions.TrimEntries))
            bits |= (byte)(name.ToUpperInvariant() switch
                { "NORMAL" => 1, "WHISTLE" => 2, "FINISH" => 4, "CLAP" => 8, _ => 0 });
        return bits;
    }

    private static int Integer(string value) => int.TryParse(value, out int n)
        ? n : throw new InvalidDataException("issue.quaver.integer");
    public static bool True(string? value) => value == "1" || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase)
        || bool.TryParse(value, out bool flag) && flag;
}
