namespace YokkoNeko.Library;

// The preview and gameplay each own their lease until the decoder releases its path.
public sealed class TrackFiles : IDisposable
{
    public static LibraryFile PreviewSource(IndexedChart chart) => chart.Metadata.Format == Core.ChartFormat.Bms
        ? chart.Preview is { } p && PlayFiles.IsAudio(p.Entry ?? p.Path) ? p : chart.File
        : chart.Audio!;

    public static (string Path, IDisposable Lease) OpenPreview(IndexedChart chart, MixTrack mix, CancellationToken token)
    {
        var source = PreviewSource(chart);
        if (source == chart.File)
        {
            var play = PlayFiles.Open(chart, token, storyboard: false, mix: mix, preview: true);
            return (play.AudioPath, play);
        }
        var files = new TrackFiles();
        try { return (files.Open(chart with { Audio = source }, token), files); }
        catch { files.Dispose(); throw; }
    }

    private readonly List<string> temporary = [];

    internal string Wave(Action<Stream> write)
    {
        string path = Path.Combine(Path.GetTempPath(), $"yokko-{Guid.NewGuid():N}.wav");
        using var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        temporary.Add(path);
        write(output);
        return path;
    }

    public string Open(IndexedChart chart, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var audio = chart.Audio ?? throw new InvalidDataException("Missing audio.");
        if (chart.Source == ChartSource.Local) return audio.Path;
        using var file = File.OpenRead(audio.Path);
        using var archive = ChartArchive.Open(file, audio, token);
        var entry = archive?.GetEntry(audio.Entry!);
        if (archive != null && entry == null) throw new InvalidDataException("Missing track.");
        using var member = entry?.Open();
        return Extract(member ?? file, entry?.Length ?? file.Length, chart, token);
    }

    internal string Extract(Stream input, long bytes, IndexedChart chart, CancellationToken token)
    {
        string name = PlayFiles.TrackName(chart);
        if (!PlayFiles.IsAudio(name) || bytes is <= 0 or > 256 * 1024 * 1024)
            throw new InvalidDataException("音频格式无效、为空或超过 256 MiB");
        return Copy(input, bytes, name, token);
    }

    // The native decoder needs a path with a known extension. Never extract a member to its own name.
    internal string Copy(Stream input, long remaining, string name, CancellationToken token)
    {
        string path = Path.Combine(Path.GetTempPath(), $"yokko-{Guid.NewGuid():N}{Path.GetExtension(name)}");
        using var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        temporary.Add(path);
        Span<byte> buffer = stackalloc byte[16384];
        while (remaining > 0)
        {
            token.ThrowIfCancellationRequested();
            int count = (int)Math.Min(buffer.Length, remaining);
            input.ReadExactly(buffer[..count]);
            output.Write(buffer[..count]);
            remaining -= count;
        }
        return path;
    }

    public void Dispose()
    {
        foreach (string path in temporary) File.Delete(path);
        temporary.Clear();
    }
}
