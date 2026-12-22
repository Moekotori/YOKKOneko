using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// Skin and chart sounds share one prepared set. Bind after the last PrepareSamplesAsync,
// so a retry or pause can reuse handles without file lookups on the input path.
internal sealed class ChartSoundBank
{
    private readonly IPreparedAudioSamplePlayback output;
    private readonly ChartSamples samples;
    private readonly PreparedAudioSampleHandle?[] handles;
    private int nextCue;

    public ChartSoundBank(IPreparedAudioSamplePlayback output, ChartSamples samples, string[] paths)
    {
        this.output = output;
        this.samples = samples;
        handles = new PreparedAudioSampleHandle?[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            if (paths[i].Length > 0 && output.TryGetPreparedSampleHandle(paths[i], out var handle))
                handles[i] = handle;
    }

    public void Restart() => nextCue = 0;

    public void Advance(double ms)
    {
        // A malformed stack of simultaneous effects must not monopolise a frame.
        int budget = 128;
        while (budget-- > 0 && nextCue < samples.Cues.Length && samples.Cues[nextCue].At <= ms)
            Trigger(samples.Cues[nextCue++].Layer, 0, true);
    }

    public int Hit(HitSample hit, TimingChange point) =>
        Trigger(hit.Layer, hit.Volume > 0 ? hit.Volume : point.Volume, false);

    private int Trigger(int layer, int inherited, bool music)
    {
        int replaced = 0;
        while (layer > 0)
        {
            ref readonly var current = ref samples.Layers[layer - 1];
            layer = current.Next;
            if (handles[current.File] is not { } handle) continue;
            double gain = (current.Volume == 0 ? inherited : current.Volume) / 100d;
            if (music && output is IPreparedAudioBusSamplePlayback bus)
                bus.TriggerPreparedSample(handle, gain, AudioSampleBus.Music);
            else if (output.TriggerPreparedSample(handle, gain)) replaced |= current.Replaces;
        }
        return replaced;
    }
}
