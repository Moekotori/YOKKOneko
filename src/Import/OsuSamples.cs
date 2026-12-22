using YokkoNeko.Core.Play;

namespace YokkoNeko.Import;

// Resolve bank/index inheritance before playback. An unavailable file falls back
// to the corresponding skin sound without losing other layers of the same hit.
internal sealed class OsuSamples(ChartBody body, byte defaultSet)
{
    private readonly Dictionary<(int Index, byte Bank, byte Effect, int Next), int> bound = new();

    public HitSample Bind(HitSample sample, TimingChange point)
    {
        byte normal = sample.Normal is >= 1 and <= 3 ? sample.Normal :
            point.SampleSet is >= 1 and <= 3 ? point.SampleSet : defaultSet;
        if (point.SampleSet == 0 && sample.Normal == 0) sample = sample with { Normal = normal };
        byte addition = sample.Addition is >= 1 and <= 3 ? sample.Addition : normal;
        int index = sample.SampleIndex > 0 ? sample.SampleIndex : point.SampleIndex;
        if (index <= 0) return sample;
        int layer = sample.Layer;
        if (layer == 0 && ((sample.Flags & 14) == 0 || (sample.Flags & 1) != 0))
            layer = Named(normal, 1, index, layer);
        for (byte bit = 2; bit <= 8; bit <<= 1)
            if ((sample.Flags & bit) != 0) layer = Named(addition, bit, index, layer);
        return sample with { Layer = layer };
    }

    private int Named(byte bank, byte effect, int index, int next)
    {
        var key = (index, bank, effect, next);
        if (bound.TryGetValue(key, out int layer)) return layer;
        string set = bank switch { 2 => "soft", 3 => "drum", _ => "normal" };
        string type = effect switch { 2 => "whistle", 4 => "finish", 8 => "clap", _ => "normal" };
        string suffix = index > 1 ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        return bound[key] = body.Layer($"{set}-hit{type}{suffix}.wav", 0, next, effect);
    }
}
