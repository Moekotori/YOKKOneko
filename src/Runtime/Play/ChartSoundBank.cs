using System.Runtime.CompilerServices;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// Skin and chart sounds share one prepared set. Bind after the last PrepareSamplesAsync,
// so a retry or pause can reuse handles without file lookups on the input path.
internal sealed class ChartSoundBank
{
    private readonly IPreparedAudioSamplePlayback output;
    private readonly ChartSamples samples;
    private readonly PreparedAudioSampleHandle?[] handles;
    private readonly ChartSlices? slices;
    private readonly KeyChange[][]? changes;
    private int nextCue;

    public ChartSoundBank(IPreparedAudioSamplePlayback output, ChartSamples samples, string[] paths, ChartSlices? slices)
    {
        this.slices = slices;
        this.output = output;
        this.samples = samples;
        if (samples.KeyChanges.Length > 0)
        {
            changes = new KeyChange[PlayChart.MaxLanes][];
            foreach (var lane in samples.KeyChanges.GroupBy(k => k.Lane))
                changes[lane.Key] = lane.OrderBy(k => k.At).ToArray();
        }
        handles = new PreparedAudioSampleHandle?[paths.Length];
        Rebind(paths);
        if (InputWarmup.First<ChartSoundBank>())
            InputWarmup.Compile(Hit, Trigger, EmptyPress);
    }

    // Replacing skin samples invalidates all handles. Keep the chart cue cursor.
    public void Rebind(string[] paths)
    {
        Array.Clear(handles);
        for (int i = 0; i < paths.Length; i++)
            if (paths[i].Length > 0 && output.TryGetPreparedSampleHandle(paths[i], out var handle))
                handles[i] = handle;
    }

    public void Restart(int from = int.MinValue)
    {
        slices?.Restart();
        SeekCues(from);
    }

    // Realign music-clock cues without rearming one-shot note slices.
    public void SeekCues(double from)
    {
        int left = 0, right = samples.Cues.Length;
        while (left < right)
        {
            int mid = left + (right - left) / 2;
            if (samples.Cues[mid].At < from) left = mid + 1;
            else right = mid;
        }
        nextCue = left;
    }

    public void Advance(double ms, bool passing)
    {
        // A malformed stack of simultaneous effects must not monopolise a frame.
        int budget = 128;
        while (budget-- > 0 && nextCue < samples.Cues.Length && samples.Cues[nextCue].At <= ms)
        {
            ref readonly var cue = ref samples.Cues[nextCue++];
            if (Storyboard.LayerEnabled(cue.StoryLayer, passing)) Trigger(cue.Layer, 0, true);
        }
    }

    public int Hit(HitSample hit, TimingChange point, in SampleCapture capture) =>
        Trigger(hit.Layer, hit.Volume > 0 ? hit.Volume : point.Volume, false, capture);

    public void SkipHit(HitSample hit)
    {
        if (slices == null) return;
        for (int layer = hit.Layer; layer > 0; layer = samples.Layers[layer - 1].Next)
            if (samples.Layers[layer - 1].Slice is > 0 and var slice) slices.Take(slice, out _);
    }

    public void Mine() => Trigger(samples.MineLayer, 100, false);

    private KeyChange? LastChange(int lane, double ms)
    {
        if (changes?[lane] is not { } keys) return null;
        int left = 0, right = keys.Length;
        while (left < right)
        {
            int mid = left + (right - left) / 2;
            if (keys[mid].At <= ms) left = mid + 1;
            else right = mid;
        }
        return left > 0 ? keys[left - 1] : null;
    }

    public void EmptyPress(int lane, double ms, in SampleCapture capture, PlayChart? bms, HitSample? target)
    {
        if (bms == null)
        {
            if (LastChange(lane, ms) is { } change) Trigger(change.Layer, 100, false, capture);
            return;
        }
        // Empty POOR uses the judged note. Outside the window the last visible
        // or invisible key sound wins, with the first note available before play.
        int layer = target is { } hit ? (hit.Muted ? 0 : hit.Layer)
            : BmsKeySound.Layer(bms.Lane(lane), ms, LastChange(lane, ms));
        if (layer > 0) Trigger(layer, 100, false, capture, preview: true);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int Trigger(int layer, int inherited, bool music, in SampleCapture capture = default, bool preview = false)
    {
        int replaced = 0;
        while (layer > 0)
        {
            ref readonly var current = ref samples.Layers[layer - 1];
            layer = current.Next;
            var prepared = handles[current.File];
            // An empty press must never steal a later BMSON hit or its chord's shared slice.
            if (current.Slice > 0 && preview) prepared = slices!.Peek(current.Slice);
            else if (current.Slice > 0 && !slices!.Take(current.Slice, out prepared))
            {
                if (prepared.HasValue) replaced |= current.Replaces;
                continue;
            }
            if (prepared is not { } handle) continue;
            double gain = (current.Volume == 0 ? inherited : current.Volume) / 100d;
            if (music && output is IPreparedAudioBusSamplePlayback bus)
                bus.TriggerPreparedSample(handle, gain, AudioSampleBus.Music);
            else if (capture.Trigger(output, handle, gain)) replaced |= current.Replaces;
        }
        return replaced;
    }
}
