using YokkoNeko.Runtime.Audio;

sealed class SampleOutput : IPreparedAudioSamplePlayback
{
    public string[] Prepared = [];
    public readonly List<double> Gains = [];
    public readonly Dictionary<uint, double> Loops = new();
    private uint sequence;
    public ValueTask PrepareSamplesAsync(IReadOnlyCollection<string> paths, CancellationToken token)
    {
        Prepared = paths.ToArray();
        if (!Prepared.All(File.Exists)) throw new Exception("missing sample during binding");
        return ValueTask.CompletedTask;
    }
    public bool TryGetPreparedSampleHandle(string path, out PreparedAudioSampleHandle handle)
    {
        handle = default;
        return Prepared.Contains(path);
    }
    public bool TriggerPreparedSample(PreparedAudioSampleHandle handle, double gain)
    {
        Gains.Add(gain);
        return true;
    }
    public bool TriggerSample(string path) => throw new NotSupportedException();
    public bool TriggerSample(string path, double gain) => throw new NotSupportedException();
    public uint StartLoopingSample(string path, double gain) => throw new NotSupportedException();
    public uint StartLoopingPreparedSample(PreparedAudioSampleHandle handle, double gain)
    {
        Loops.Add(++sequence, gain);
        return sequence;
    }
    public bool StopLoopingSample(uint id) => Loops.Remove(id);
}
