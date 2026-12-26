using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

public delegate void MixTrack(PlayChart chart, string[] paths, Stream wave, bool preview, CancellationToken token);

// Owns only the selected difficulty's temporary audio, including across retries.
public sealed class PlayFiles : IDisposable
{
    public PlayChart Chart { get; }
    public string AudioPath { get; private set; } = "";
    public StoryVideo[] Videos { get; private set; } = [];
    public string? VideoPath => Videos.Length == 0 ? null : Videos[0].Path;
    public string[] SamplePaths { get; }
    public bool MusicRendered { get; private set; }
    // The scene takes ownership before decoding, so a retry retains only GPU textures.
    private byte[]?[] images = [];
    public byte[]?[] TakeStoryboardImages()
    {
        var result = images;
        images = [];
        return result;
    }
    private readonly TrackFiles temporary = new();

    private PlayFiles(PlayChart chart)
    {
        Chart = chart;
        SamplePaths = new string[chart.Samples.Files.Length];
        Array.Fill(SamplePaths, "");
    }

    internal static bool IsAudio(string path) => IsAudioExtension(Path.GetExtension(path.AsSpan()));

    internal static bool IsAudioExtension(ReadOnlySpan<char> extension) =>
        extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".wav", StringComparison.OrdinalIgnoreCase);

    internal static string TrackName(IndexedChart chart) => chart.Source == ChartSource.Lazer
        ? chart.Metadata.AudioName ?? "" : chart.Audio!.Entry ?? chart.Audio.Path;

    public static bool Supported(IndexedChart chart) =>
        chart.Metadata is { Format: ChartFormat.Bms, Keys: 4 or 5 or 7 or 9 or 10 or 14, NoteCount: > 0, HasBmsSamples: true } ||
        chart.Metadata is { Format: ChartFormat.OsuMania or ChartFormat.Malody or ChartFormat.Quaver or ChartFormat.Etterna,
            Keys: 4 or 7, HasScratch: false, NoteCount: not 0 } && chart.Audio != null && IsAudio(TrackName(chart));

    // Preview only needs the timeline. Do not extract the soundtrack or any hit samples.
    public static PlayChart ReadNotes(IndexedChart chart, CancellationToken token, bool autoScratch = false)
    {
        token.ThrowIfCancellationRequested();
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        return ReadNotes(chart, file, archive, token, autoScratch: autoScratch);
    }

    // Check one downloaded difficulty without extracting a soundtrack or mixing BMS on disk.
    internal static bool HasPackedMusic(IndexedChart chart, CancellationToken token)
    {
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        var notes = ReadNotes(chart, file, archive, token);
        if (chart.Metadata.Format != ChartFormat.Bms) return Readable(Find(archive, chart.Audio!));
        var assets = new PlayAssets(chart, archive, token);
        foreach (string raw in notes.Samples.Files)
        {
            token.ThrowIfCancellationRequested();
            foreach (string name in SampleNames(raw, true))
                if (Readable(assets.Resolve(name).Member)) return true;
        }
        return false;

        static bool Readable(ZipArchiveEntry? entry)
        {
            if (entry is not { Length: > 0 and <= 256 * 1024 * 1024 }) return false;
            using var input = entry.Open();
            return input.ReadByte() >= 0;
        }
    }

    private static ZipArchiveEntry? Find(ZipArchive? archive, LibraryFile source) =>
        archive?.GetEntry(source.Entry!) ??
        (archive == null ? null : throw new InvalidDataException("压缩包内缺少文件，请重新扫描"));

    private static PlayChart ReadNotes(IndexedChart chart, Stream file, ZipArchive? archive, CancellationToken token,
        PlayAssets? assets = null, bool storyboard = false, bool autoScratch = false)
    {
        var entry = Find(archive, chart.File);
        long length = entry?.Length ?? file.Length;
        if (length is <= 0 or > ChartIndexer.MaxChartBytes) throw new InvalidDataException("谱面大小无效");
        using var member = entry?.Open();
        var bytes = new byte[length];
        (member ?? file).ReadExactly(bytes);
        // stable database summaries only carry osu!'s MD5 until the difficulty is opened.
        var digest = chart.Sha256 != null ? SHA256.HashData(bytes) : MD5.HashData(bytes);
        if (!Convert.ToHexString(digest).Equals(chart.Sha256 ?? chart.OsuMd5, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("谱面内容已变动，请重新扫描");
        return ChartReader.ReadPlayable(bytes, chart.Extension, chart.Metadata.DifficultyIndex, token,
            assets?.SharedStoryboard(token) ?? default, readStoryboard: storyboard, autoScratch: autoScratch);
    }

    public static PlayFiles Open(IndexedChart chart, CancellationToken token, bool storyboard = true,
        MixTrack? mix = null, bool preview = false, bool autoScratch = false)
    {
        token.ThrowIfCancellationRequested();
        if (!Supported(chart)) throw new InvalidDataException("需要带采样的 BMS 或带音轨的 4K / 7K 谱面");
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        // Disabling the visual layer must not silence samples authored in the shared script.
        bool bms = chart.Metadata.Format == ChartFormat.Bms;
        PlayAssets? assets = bms || chart.Metadata.Format == ChartFormat.OsuMania
            ? new(chart, archive, token) : null;
        var notes = ReadNotes(chart, file, archive, token, assets, storyboard, autoScratch);
        var audio = chart.Audio!;
        var result = new PlayFiles(notes);
        try
        {
            if (bms)
            {
                result.ResolveSamples(chart, assets!, token);
                result.PrepareMusic(mix, preview, token);
            }
            else if (chart.Source == ChartSource.Local) result.AudioPath = audio.Path;
            else
            {
                var song = Find(archive, audio);
                using var input = song?.Open() ?? File.OpenRead(audio.Path);
                long lengthBytes = song?.Length ?? input.Length;
                result.AudioPath = result.temporary.Extract(input, lengthBytes, chart, token);
            }
            if (!bms && result.SamplePaths.Length > 0)
                result.ResolveSamples(chart, assets ?? new PlayAssets(chart, archive, token), token);
            if (notes.Storyboard is { } board)
            {
                result.images = assets!.ReadImages(board, token);
                if (board.Videos.Length > 0) result.Videos = assets.OpenVideos(board, result.temporary, token);
            }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private void PrepareMusic(MixTrack? mix, bool preview, CancellationToken token)
    {
        if (!SamplePaths.Any(p => p.Length > 0))
            throw new InvalidDataException("找不到 BMS 引用的 WAV、OGG 或 MP3 采样");
        var samples = Chart.Samples;
        if (!preview && samples.Cues is [{ At: 0 } cue] &&
            samples.Layers[cue.Layer - 1] is { Slice: 0, Next: 0 } &&
            SamplePaths[samples.Layers[cue.Layer - 1].File] is { Length: > 0 } single)
            AudioPath = single;
        else if (mix != null)
            AudioPath = temporary.Wave(stream => mix(Chart, SamplePaths, stream, preview, token));
        else
        {
            // Readers without an offline mixer can still schedule cues on the runtime music bus.
            AudioPath = temporary.Wave(stream =>
            {
                int bytes = checked((Chart.EndMs + 3000) * 16);
                using var w = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true);
                w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16);
                w.Write((short)1); w.Write((short)1); w.Write(8000); w.Write(16000);
                w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
                stream.SetLength(44L + bytes);
            });
            return;
        }
        MusicRendered = true;
        // Background-only files must not consume space in the real-time hit bank.
        var required = new bool[SamplePaths.Length];
        if (samples.MineLayer > 0) required[samples.Layers[samples.MineLayer - 1].File] = true;
        foreach (var change in samples.KeyChanges)
            if (change.Layer > 0) required[samples.Layers[change.Layer - 1].File] = true;
        for (int lane = 0; lane < Chart.Keys; lane++)
            foreach (ref readonly var note in Chart.Lane(lane))
                for (int layer = note.Sample.Layer; layer > 0; layer = samples.Layers[layer - 1].Next)
                    required[samples.Layers[layer - 1].File] = true;
        for (int i = 0; i < required.Length; i++)
            if (!required[i]) SamplePaths[i] = "";
    }

    private void ResolveSamples(IndexedChart chart, PlayAssets assets, CancellationToken token)
    {
        var names = Chart.Samples.Files;
        bool bms = chart.Metadata.Format == ChartFormat.Bms;
        bool byStem = bms || chart.Metadata.Format == ChartFormat.OsuMania;
        long budget = (bms ? 256L : 64L) << 20;
        for (int i = 0; i < names.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            foreach (string name in SampleNames(names[i], byStem))
            {
                try
                {
                    var (entry, path) = assets.Resolve(name);
                    if (entry == null && path == null) continue;
                    long length = entry?.Length ?? new FileInfo(path!).Length;
                    if (length <= 0 || length > budget || !bms && length > 16 * 1024 * 1024) continue;
                    budget -= length;
                    if (chart.Source == ChartSource.Local) SamplePaths[i] = path!;
                    else
                    {
                        using var input = entry?.Open() ?? File.OpenRead(path!);
                        SamplePaths[i] = temporary.Copy(input, length, name, token);
                    }
                    break;
                }
                catch (Exception e) when (ScanBuilder.FileError(e)) { /* Optional. Keep the skin fallback. */ }
            }
        }
    }

    private static IEnumerable<string> SampleNames(string raw, bool byStem)
    {
        if (LibraryPaths.RelativeName(raw) is not { } name) yield break;
        if (IsAudio(name)) yield return name;
        else if (Path.HasExtension(name) && !name.EndsWith(".flac", StringComparison.OrdinalIgnoreCase)) yield break;
        if (!byStem) yield break;
        // BMS packs often transcode WAV to OGG without changing the chart.
        foreach (string extension in new[] { ".wav", ".ogg", ".mp3" })
            if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                yield return Path.ChangeExtension(name, extension);
    }

    public void Dispose()
    {
        images = [];
        temporary.Dispose();
    }
}
