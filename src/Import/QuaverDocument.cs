using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

// Consume YAML events without deserializing arbitrary tagged objects. Aliases may
// only copy an already parsed pair of numbers, never a YAML graph.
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
    private Dictionary<AnchorName, (double At, double Value)>? scrollAnchors;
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
                    case "TimingPoints" or "HitObjects" or "SliderVelocities" or "ScrollVelocities" or "ScrollSpeedFactors"
                        or "CustomAudioSamples" or "SoundEffects":
                        doc.Sequence(parser, key, doc.Default, playing, token);
                        break;
                    case "TimingGroups" when playing && parser.Accept<MappingStart>(out _):
                        doc.ReadGroups(parser, token);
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
        catch (YamlException ex) { throw new InvalidDataException($"无效的 Quaver YAML（第 {ex.Start.Line} 行）", ex); }
        return doc;
    }

    private void ReadGroups(IParser p, CancellationToken token)
    {
        p.Consume<MappingStart>();
        while (!p.TryConsume<MappingEnd>(out _))
        {
            token.ThrowIfCancellationRequested();
            string id = p.Consume<Scalar>().Value;
            if (!p.TryConsume<MappingStart>(out _)) { p.SkipThisAndNestedEvents(); continue; }
            if (Groups.Count >= 4096 || !Groups.TryAdd(id, new()))
                throw new InvalidDataException("Quaver 流速组过多或重复");
            var group = Groups[id];
            while (!p.TryConsume<MappingEnd>(out _))
            {
                string key = p.Consume<Scalar>().Value;
                if (key is "ScrollVelocities" or "SliderVelocities" or "ScrollSpeedFactors") Sequence(p, key, group, true, token);
                else if (key == "InitialScrollVelocity") group.Initial = (float)ChartReader.Number(p.Consume<Scalar>().Value);
                else p.SkipThisAndNestedEvents();
            }
        }
    }

    private void Sequence(IParser p, string section, Group group, bool playing, CancellationToken token)
    {
        if (p.TryConsume<Scalar>(out var empty))
        {
            if (empty.Value is "" or "null" or "~") return;
            throw new InvalidDataException($"Quaver {section} 不是列表");
        }
        p.Consume<SequenceStart>();
        bool scroll = section is "SliderVelocities" or "ScrollVelocities" or "ScrollSpeedFactors";
        while (!p.TryConsume<SequenceEnd>(out _))
        {
            token.ThrowIfCancellationRequested();
            if (++records > 750_000) throw new InvalidDataException("Quaver 事件过多");
            if (scroll && p.TryConsume<AnchorAlias>(out var alias))
            {
                // Scans skip named groups, which may own this anchor. Resolve
                // references only when constructing all groups for gameplay.
                if (!playing) continue;
                if (scrollAnchors == null || !scrollAnchors.TryGetValue(alias.Value, out var change))
                    throw new InvalidDataException("无效的 Quaver 变速事件引用");
                AddScroll(change.At, change.Value);
                continue;
            }
            double start = 0, end = 0, bpm = 0, multiplier = 0;
            int lane = 0, meter = 4, sample = 0, volume = 100;
            string? id = null, path = null;
            bool mine = false, hidden = false;
            byte flags = 0;
            List<Sound>? sounds = null;
            var anchor = p.Consume<MappingStart>().Anchor;
            while (!p.TryConsume<MappingEnd>(out _))
            {
                string key = p.Consume<Scalar>().Value;
                if (key == "KeySounds" && playing && p.TryConsume<SequenceStart>(out _))
                {
                    sounds = [];
                    while (!p.TryConsume<SequenceEnd>(out _))
                    {
                        if (sounds.Count >= 32) throw new InvalidDataException("单个音符采样过多");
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
                    case "TimingGroup": id = value; break;
                    case "Multiplier":
                        // The Quaver player treats a NaN SV interval as a stop.
                        multiplier = section is "SliderVelocities" or "ScrollVelocities" &&
                            value.Equals(".nan", StringComparison.OrdinalIgnoreCase) ? 0 : (float)ChartReader.Number(value);
                        break;
                    case "Path": path = value; break;
                    case "Sample": sample = Integer(value); break;
                    case "Volume": volume = Integer(value); break;
                }
            }
            if (Math.Abs(start) > 100_000_000) throw new InvalidDataException("无效的 Quaver 时间点");
            if (section != "HitObjects") start = (float)start;
            if (scroll)
            {
                if (!playing) continue;
                if (!anchor.IsEmpty) (scrollAnchors ??= [])[anchor] = (start, multiplier);
                AddScroll(start, multiplier);
                continue;
            }
            switch (section)
            {
                case "TimingPoints": Tempos.Add(new(start, bpm, meter > 0 ? meter : 4, hidden)); break;
                case "HitObjects": Hits.Add(new(start, end, lane, mine, flags, id, sounds)); break;
                case "CustomAudioSamples" when playing: Samples.Add(path); break;
                case "SoundEffects" when playing: Effects.Add((start, new(sample, volume))); break;
            }
        }

        void AddScroll(double at, double value)
        {
            if (section == "ScrollSpeedFactors") group.Factors.Add(new(at, value));
            else group.Velocities.Add(new(at, value));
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
        ? n : throw new InvalidDataException("无效的 Quaver 整数");
    public static bool True(string? value) => value == "1" || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase)
        || bool.TryParse(value, out bool flag) && flag;
}
