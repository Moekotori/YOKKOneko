using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Skins;

public interface ISkinSounds : IDisposable
{
    IReadOnlyDictionary<int, string> Paths { get; }
}

// Bind paths once before playback. On a hit only fixed slots and predecoded handles are touched.
public sealed class SkinSoundBank(IPreparedAudioSamplePlayback output, bool layered)
{
    private readonly PreparedAudioSampleHandle?[] handles = new PreparedAudioSampleHandle?[13];

    public async Task BindAsync(ISkinSounds files, CancellationToken token, string[]? chartPaths = null)
    {
        var paths = files.Paths.Values.Concat(chartPaths ?? []).Where(p => p.Length > 0).ToArray();
        await output.PrepareSamplesAsync(paths, token).ConfigureAwait(false);
        foreach (var (slot, path) in files.Paths)
            if (output.TryGetPreparedSampleHandle(path, out var handle)) handles[slot] = handle;
    }

    public void Hit(HitSample sample, TimingChange point, int replaced = 0)
    {
        int normal = sample.Normal is >= 1 and <= 3 ? sample.Normal : point.SampleSet;
        int addition = sample.Addition is >= 1 and <= 3 ? sample.Addition : normal;
        double gain = (sample.Volume is > 0 and <= 100 ? sample.Volume : point.Volume) / 100d;
        if ((replaced & 1) == 0 && (layered || (sample.Flags & 14) == 0 || (sample.Flags & 1) != 0))
            Trigger(normal, 0, gain);
        int flags = sample.Flags & ~replaced;
        if ((flags & 2) != 0) Trigger(addition, 1, gain);
        if ((flags & 4) != 0) Trigger(addition, 2, gain);
        if ((flags & 8) != 0) Trigger(addition, 3, gain);
    }

    private void Trigger(int bank, int type, double gain)
    {
        int slot = (Math.Clamp(bank, 1, 3) - 1) * 4 + type;
        if ((handles[slot] ?? handles[type]) is { } handle)
            output.TriggerPreparedSample(handle, gain);
    }

    public void BreakCombo()
    {
        if (handles[12] is { } handle) output.TriggerPreparedSample(handle, 1);
    }

    public ValueTask ReleaseAsync() => output.PrepareSamplesAsync(Array.Empty<string>());
}
