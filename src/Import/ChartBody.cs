using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Import;

// Only allocated for the difficulty being started. Scans retain summaries, not play objects.
internal sealed class ChartBody
{
    public List<Note> Notes { get; } = [];
    public ChartTiming? Timing { get; set; }
    public bool ReadStoryboard { get; init; }
    public ReadOnlyMemory<byte> SharedStoryboard { get; init; }
    public Storyboard? Storyboard { get; set; }
    public int AudioLeadInMs { get; set; }
    public int SampleLimit { get; init; } = 512;
    public bool AutoScratch { get; init; }
    public BmsHoldMode HoldMode { get; set; }
    public List<KeyChange> KeyChanges { get; } = [];
    public int MineLayer { get; set; }
    public double ReplayOffsetMs { get; set; }
    private readonly Dictionary<string, int> paths = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SampleLayer> layers = [];
    private readonly List<SampleSlice> slices = [];
    private readonly List<SampleCue> cues = [];

    public int Layer(string? path, int volume, int next = 0, byte replaces = 1, int slice = 0)
    {
        if (string.IsNullOrWhiteSpace(path)) return next;
        if (!paths.TryGetValue(path, out int index))
        {
            if (paths.Count >= SampleLimit) return next;
            paths[path] = index = paths.Count;
        }
        if (layers.Count >= 500_000) throw new InvalidDataException("谱面采样过多");
        layers.Add(new(index, (byte)Math.Clamp(volume, 0, 100), next, replaces, slice));
        return layers.Count;
    }

    public int Slice(string path, double start, double end)
    {
        if (!paths.TryGetValue(path, out int file))
        {
            if (paths.Count >= SampleLimit) throw new InvalidDataException("BMSON 音频文件过多");
            paths[path] = file = paths.Count;
        }
        slices.Add(new(file, start, end));
        return slices.Count;
    }

    public void CueLayer(double at, int layer)
    {
        if (layer > 0) cues.Add(new(at, layer));
    }

    public void Cue(double at, string? path, int volume, StoryLayer storyLayer = StoryLayer.Background)
    {
        if (volume <= 0 || string.IsNullOrWhiteSpace(path)) return;
        if (!double.IsFinite(at) || Math.Abs(at) > 86_400_000) throw new InvalidDataException("采样时间无效");
        int layer = Layer(path, volume);
        if (layer != 0) cues.Add(new(at, layer, storyLayer));
    }

    public ChartSamples Samples() => layers.Count == 0 ? ChartSamples.Empty :
        new(paths.Keys.ToArray(), layers.ToArray(), cues.OrderBy(c => c.At).ToArray())
            { KeyChanges = KeyChanges.ToArray(), MineLayer = MineLayer, Slices = slices.ToArray() };
}

internal sealed class NoteSummary(ChartBody? body, int keys)
{
    public string? ReplayKey { get; set; }
    public int Count { get; private set; }
    public int Holds { get; private set; }
    private int first = int.MaxValue, last = int.MinValue;
    public int? End => Count == 0 ? null : last;
    public double? Length => Count == 0 ? null : last - first;

    public void Add(int lane, double start, double end, byte color, HitSample sample = default,
        NoteKind kind = NoteKind.Normal, int group = 0, byte mineDamage = 0)
    {
        int head = Milliseconds(start), tail = Milliseconds(end);
        if ((uint)lane >= keys || tail < head || ++Count > 250_000)
            throw new InvalidDataException("音符轨道、长条或数量无效");
        if (tail > head) Holds++;
        first = Math.Min(head, first);
        last = Math.Max(tail, last);
        body?.Notes.Add(new(lane, head, tail)
            { BeatColor = color, Sample = sample, Kind = kind, ScrollGroup = group, MineDamage = mineDamage });
    }

    private static int Milliseconds(double value) => double.IsFinite(value) && value is >= -1000 and <= 86_400_000
        ? (int)Math.Round(value, MidpointRounding.AwayFromZero)
        : throw new InvalidDataException("音符时间超出支持范围");

    // Etterna note colours are defined on a 48-row-per-beat grid.
    public static byte Color(double beat)
    {
        long row = (long)Math.Round(beat * 48);
        ReadOnlySpan<int> steps = [48, 24, 16, 12, 8, 6, 4, 3];
        for (byte i = 0; i < steps.Length; i++)
            if (row % steps[i] == 0) return i;
        return 8;
    }
}
