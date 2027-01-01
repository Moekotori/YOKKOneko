namespace YokkoNeko.Library;

// The preview and gameplay each own their lease until the decoder releases its path.
public sealed class TrackFiles : IDisposable
{
    public static LibraryFile PreviewSource(IndexedChart chart)
    {
        if (chart.Metadata.Format is Core.ChartFormat.Bms or Core.ChartFormat.Djmax or Core.ChartFormat.Etterna &&
            chart.Preview is { } preview && PlayFiles.IsAudio(preview.Entry ?? preview.Path)) return preview;
        return chart.UsesSampleTrack || PlayFiles.IsVirtual(chart) ? chart.File : chart.Audio!;
    }

    public static double PreviewStart(IndexedChart chart, int virtualDurationMs)
    {
        if (chart.Metadata.Format == Core.ChartFormat.Etterna && chart.Preview != null &&
            chart.Preview != chart.Audio && PreviewSource(chart) == chart.Preview) return 0;
        int requested = chart.Metadata.PreviewTimeMs ?? -1;
        return virtualDurationMs > 0 && (requested < 0 || requested > virtualDurationMs)
            ? virtualDurationMs * .4 : Math.Max(0, requested);
    }

    public static (string Path, IDisposable Lease, int VirtualDurationMs) OpenPreview(
        IndexedChart chart, MixTrack mix, CancellationToken token)
    {
        // Preview has no sample bus. Read only the timeline, even for maps with
        // hundreds of keysounds. Gameplay resolves those separately.
        if (PlayFiles.NeedsVirtualClock(chart))
            return ("", new TrackFiles(), PlayFiles.VirtualLength(PlayFiles.ReadNotes(chart, token)));
        var source = PreviewSource(chart);
        if (source == chart.File)
        {
            var play = PlayFiles.Open(chart, token, storyboard: false, mix: mix, preview: true);
            return (play.AudioPath, play, 0);
        }
        var files = new TrackFiles();
        try { return (files.Open(chart with { Audio = source }, token), files, 0); }
        catch { files.Dispose(); throw; }
    }

    private readonly List<string> temporary = [];

    // Run the normal device clock when the chart deliberately has no backing track.
    // Keep gameplay hit samples and storyboard cues on their usual real-time buses.
    internal string SilentWave(int endMs) => Wave(stream =>
    {
        int bytes = checked((endMs + 3000) * 16);
        if (bytes > 256 * 1024 * 1024) throw new InvalidDataException("issue.audio.silence");
        using var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        writer.Write("RIFF"u8); writer.Write(36 + bytes); writer.Write("WAVEfmt "u8); writer.Write(16);
        writer.Write((short)1); writer.Write((short)1); writer.Write(8000); writer.Write(16000);
        writer.Write((short)2); writer.Write((short)16); writer.Write("data"u8); writer.Write(bytes);
        stream.SetLength(44L + bytes);
    });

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
        var audio = chart.Audio ?? throw new InvalidDataException("issue.audio.missing");
        if (chart.Source == ChartSource.Local) return audio.Path;
        using var file = File.OpenRead(audio.Path);
        using var archive = ChartArchive.Open(file, audio, token);
        var entry = archive?.GetEntry(audio.Entry!);
        if (archive != null && entry == null) throw new InvalidDataException("issue.audio.track");
        using var member = entry?.Open();
        return Extract(member ?? file, entry?.Length ?? file.Length, chart, token);
    }

    internal string Extract(Stream input, long bytes, IndexedChart chart, CancellationToken token)
    {
        if (!PlayFiles.SupportsTrack(chart) || bytes is <= 0 or > 256 * 1024 * 1024)
            throw new InvalidDataException("issue.audio.format");
        return Copy(input, bytes, PlayFiles.TrackName(chart), token);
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
