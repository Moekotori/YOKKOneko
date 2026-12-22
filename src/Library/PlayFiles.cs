using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

// Owns only the selected difficulty's temporary audio, including across retries.
public sealed class PlayFiles : IDisposable
{
    public PlayChart Chart { get; }
    public string AudioPath { get; private set; } = "";
    public string[] SamplePaths { get; }
    private readonly TrackFiles temporary = new();

    private PlayFiles(PlayChart chart)
    {
        Chart = chart;
        SamplePaths = new string[chart.Samples.Files.Length];
        Array.Fill(SamplePaths, "");
    }

    internal static bool IsAudio(string path) => Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".ogg" or ".wav";

    internal static string TrackName(IndexedChart chart) => chart.Source == ChartSource.Lazer
        ? chart.Metadata.AudioName ?? "" : chart.Audio!.Entry ?? chart.Audio.Path;

    public static bool Supported(IndexedChart chart) =>
        chart.Metadata is { Format: ChartFormat.OsuMania or ChartFormat.Malody or ChartFormat.Quaver or ChartFormat.Etterna,
            Keys: 4 or 7, HasScratch: false, NoteCount: not 0 } && chart.Audio != null && IsAudio(TrackName(chart));

    // Preview only needs the timeline. Do not extract the soundtrack or any hit samples.
    public static PlayChart ReadNotes(IndexedChart chart, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        return ReadNotes(chart, file, archive, token);
    }

    private static ZipArchiveEntry? Find(ZipArchive? archive, LibraryFile source) =>
        archive?.GetEntry(source.Entry!) ??
        (archive == null ? null : throw new InvalidDataException("压缩包内缺少文件，请重新扫描"));

    private static PlayChart ReadNotes(IndexedChart chart, Stream file, ZipArchive? archive, CancellationToken token)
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
        return ChartReader.ReadPlayable(bytes, chart.Extension, chart.Metadata.DifficultyIndex, token);
    }

    public static PlayFiles Open(IndexedChart chart, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!Supported(chart)) throw new InvalidDataException("需要 4K / 7K 谱面及 MP3、OGG 或 WAV 音频");
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        var notes = ReadNotes(chart, file, archive, token);
        var audio = chart.Audio!;
        var result = new PlayFiles(notes);
        try
        {
            if (chart.Source == ChartSource.Local) result.AudioPath = audio.Path;
            else
            {
                var song = Find(archive, audio);
                using var input = song?.Open() ?? File.OpenRead(audio.Path);
                long lengthBytes = song?.Length ?? input.Length;
                result.AudioPath = result.temporary.Extract(input, lengthBytes, chart, token);
            }
            if (result.SamplePaths.Length > 0) result.ResolveSamples(chart, archive, token);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private void ResolveSamples(IndexedChart chart, ZipArchive? archive, CancellationToken token)
    {
        var names = Chart.Samples.Files;
        string folder = Path.GetDirectoryName(chart.File.Path)!;
        bool osu = chart.Metadata.Format == ChartFormat.OsuMania;
        var lazer = LazerFiles.ForSamples(chart, names.SelectMany(n => SampleNames(n, osu)), token);
        var packed = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        if (archive != null)
        {
            string prefix = ChartArchive.Folder(LibraryPaths.RelativeName(chart.File.Entry)!);
            foreach (var entry in archive.Entries)
            {
                token.ThrowIfCancellationRequested();
                if (LibraryPaths.RelativeName(entry.FullName) is { } path &&
                    path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && IsAudio(path))
                    packed.TryAdd(path[prefix.Length..], entry);
            }
        }
        long budget = 64 * 1024 * 1024;
        for (int i = 0; i < names.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            foreach (string name in SampleNames(names[i], osu))
            {
                try
                {
                    var entry = packed.GetValueOrDefault(name);
                    var path = chart.Source == ChartSource.Local
                        ? LibraryPaths.LocalAsset(folder, name)?.Path : lazer?.Get(name)?.Path;
                    if (entry == null && path == null) continue;
                    long length = entry?.Length ?? new FileInfo(path!).Length;
                    if (length is <= 0 or > 16 * 1024 * 1024 || length > budget) continue;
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

    private static IEnumerable<string> SampleNames(string raw, bool osu)
    {
        if (LibraryPaths.RelativeName(raw) is not { } name) yield break;
        if (IsAudio(name)) yield return name;
        else if (Path.HasExtension(name)) yield break;
        if (!osu) yield break;
        // osu! indexes a sample bank by stem, so normal-hitnormal2 may also be OGG or MP3.
        foreach (string extension in new[] { ".wav", ".ogg", ".mp3" })
            if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                yield return Path.ChangeExtension(name, extension);
    }

    public void Dispose() => temporary.Dispose();
}
