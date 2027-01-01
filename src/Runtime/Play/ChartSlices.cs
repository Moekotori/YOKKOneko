using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// Keep long BMSON stems out of the short one-shot bank. Only slices actually
// used for gameplay need handles when the backing track is already rendered.
internal sealed class ChartSlices
{
    private readonly bool[] played;
    private readonly int[] ids;
    private PreparedAudioSampleHandle?[] handles = [];
    private readonly AudioSliceRequest[] requests;
    public string[] WholePaths { get; }

    public ChartSlices(PlayChart chart, string[] paths, bool musicRendered)
    {
        var samples = chart.Samples;
        WholePaths = new string[paths.Length];
        Array.Fill(WholePaths, "");
        ids = new int[samples.Slices.Length + 1];
        played = new bool[ids.Length];
        var load = new List<AudioSliceRequest>();
        void Collect(int layer)
        {
            while (layer > 0)
            {
                var item = samples.Layers[layer - 1];
                layer = item.Next;
                string path = paths[item.File];
                if (path.Length == 0) continue;
                if (item.Slice == 0) WholePaths[item.File] = path;
                else if (ids[item.Slice] == 0)
                {
                    var slice = samples.Slices[item.Slice - 1];
                    load.Add(new(path, slice.StartMs, slice.EndMs));
                    ids[item.Slice] = load.Count;
                }
            }
        }
        Collect(samples.MineLayer);
        foreach (var change in samples.KeyChanges) Collect(change.Layer);
        if (!musicRendered)
            foreach (var cue in samples.Cues) Collect(cue.Layer);
        for (int lane = 0; lane < chart.Keys; lane++)
            foreach (ref readonly var note in chart.Lane(lane)) Collect(note.Sample.Layer);
        requests = load.ToArray();
    }

    public async ValueTask BindAsync(IPreparedAudioSamplePlayback output, CancellationToken token)
    {
        if (requests.Length > 0 && output is ISlicedAudioSamplePlayback sliced)
            handles = await sliced.PrepareSlicesAsync(requests, token).ConfigureAwait(false);
    }

    public void Restart() => Array.Clear(played);

    public PreparedAudioSampleHandle? Peek(int slice)
    {
        int index = ids[slice] - 1;
        return (uint)index < handles.Length ? handles[index] : null;
    }

    public bool Take(int slice, out PreparedAudioSampleHandle? handle)
    {
        handle = Peek(slice);
        if (played[slice]) return false;
        played[slice] = true;
        return true;
    }
}
