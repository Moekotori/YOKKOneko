using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

// Owns at most one temporary track for the lifetime of this difficulty (including retries).
public sealed class PlayFiles : IDisposable
{
    public PlayChart Chart { get; }
    public string AudioPath { get; }
    private readonly bool temporary;

    private PlayFiles(PlayChart chart, string audioPath, bool temporary)
        => (Chart, AudioPath, this.temporary) = (chart, audioPath, temporary);

    private static string Extension(IndexedChart chart) =>
        Path.GetExtension(chart.Metadata.AudioName ?? "").ToLowerInvariant();

    public static bool Supported(IndexedChart chart) =>
        chart.Metadata is { Format: ChartFormat.OsuMania, Keys: 4 or 7, NoteCount: not 0 } && chart.Audio != null &&
        Extension(chart) is ".mp3" or ".ogg" or ".wav";

    public static PlayFiles Open(IndexedChart chart, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!Supported(chart)) throw new InvalidDataException("需要 4K / 7K 谱面及 MP3、OGG 或 WAV 音频");
        using var file = File.OpenRead(chart.File.Path);
        using var archive = chart.File.Entry == null ? null : new ZipArchive(file, ZipArchiveMode.Read, true);
        ZipArchiveEntry? Find(LibraryFile source) => archive?.GetEntry(source.Entry!) ??
            (archive == null ? null : throw new InvalidDataException("压缩包内缺少文件，请重新扫描"));
        var entry = Find(chart.File);
        long length = entry?.Length ?? file.Length;
        if (length is <= 0 or > ChartIndexer.MaxChartBytes) throw new InvalidDataException("谱面大小无效");
        using var member = entry?.Open();
        var bytes = new byte[length];
        (member ?? file).ReadExactly(bytes);
        // stable database summaries only carry osu!'s MD5 until the difficulty is opened.
        var digest = chart.Sha256 != null ? SHA256.HashData(bytes) : MD5.HashData(bytes);
        if (!Convert.ToHexString(digest).Equals(chart.Sha256 ?? chart.OsuMd5, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("谱面内容已变动，请重新扫描");
        var notes = ChartReader.ReadMania(bytes, token);
        var audio = chart.Audio!;
        if (chart.Source == ChartSource.Local) return new(notes, audio.Path, false);

        // Native decoders need a real filename with an extension. Never use archive names as paths.
        var song = Find(audio);
        using var input = song?.Open() ?? File.OpenRead(audio.Path);
        long remaining = song?.Length ?? input.Length;
        if (remaining is <= 0 or > 256 * 1024 * 1024) throw new InvalidDataException("音频为空或超过 256 MiB");
        var result = new PlayFiles(notes, Path.Combine(Path.GetTempPath(), $"yokko-{Guid.NewGuid():N}{Extension(chart)}"), true);
        try
        {
            using var output = File.Open(result.AudioPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var buffer = new byte[65536];
            while (remaining > 0)
            {
                token.ThrowIfCancellationRequested();
                int count = (int)Math.Min(buffer.Length, remaining);
                input.ReadExactly(buffer.AsSpan(0, count));
                output.Write(buffer, 0, count);
                remaining -= count;
            }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (temporary) File.Delete(AudioPath);
    }
}
