using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

internal sealed class ChartIndexer(ScanBuilder scan, CancellationToken token,
    Dictionary<LibraryFile, IndexedChart>? shared = null)
{
    public const int MaxChartBytes = 16 * 1024 * 1024;
    private readonly Dictionary<LibraryFile, IndexedChart> cache = shared ?? new();

    // All seeding finishes before a folder walk starts. Workers only read this table.
    public ChartIndexer ForWorker(ScanBuilder worker) => new(worker, token, cache);

    public void SeedChart(IndexedChart chart, HashSet<string>? changes)
    {
        if (changes?.Contains(chart.File.Path) != true) cache.TryAdd(chart.File, chart);
    }

    public void Seed(ScanResult? previous, HashSet<string>? changes)
    {
        if (previous == null) return;
        cache.EnsureCapacity(previous.Charts.Count);
        foreach (var chart in previous.Charts)
        {
            token.ThrowIfCancellationRequested();
            SeedChart(chart, changes);
        }
    }

    public void ReadChart(ChartSource source, LibraryFile file, FileInfo container, string extension,
        ZipArchiveEntry? member, Func<string, LibraryFile?> resolve)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            long size = container.Length, ticks = container.LastWriteTimeUtc.Ticks;
            ChartMetadata? metadata;
            string? sha;
            string? md5;
            if (cache.TryGetValue(file, out var old) && old.FileSize == size &&
                old.LastWriteUtcTicks == ticks && old.Source == source)
            {
                metadata = old.Metadata;
                sha = old.Sha256;
                md5 = old.OsuMd5;
                scan.Reuse();
            }
            else if (source == ChartSource.Local && size is > 0 and <= MaxChartBytes &&
                scan.Stable?.Find(file.Path, ticks) is { } row && !scan.ForceRead(file.Path))
            {
                metadata = row.Metadata;
                md5 = row.Md5;
                sha = null;
            }
            else
            {
                long length = member?.Length ?? size;
                if (length is <= 0 or > MaxChartBytes) throw new InvalidDataException("Invalid chart size.");
                using var stream = member?.Open() ?? container.OpenRead();
                (metadata, sha, md5) = Parse(stream, (int)length, extension, token);
                if (metadata == null)
                {
                    scan.Skip(file);
                    return;
                }
            }

            LibraryFile? Asset(string? raw, bool audio = false)
            {
                if (LibraryPaths.RelativeName(raw) is not { } name) return null;
                var found = resolve(name);
                if (found == null && audio && metadata.Format == ChartFormat.Bms)
                {
                    foreach (string ext in new[] { ".ogg", ".wav", ".mp3", ".flac" })
                        if (resolve(Path.ChangeExtension(name, ext)) is { } alternative) return alternative;
                }
                return found;
            }

            var background = Asset(metadata.BackgroundName);
            if (source == ChartSource.Local && metadata.Osu != null)
                background ??= scan.Stable?.Cover(metadata.BeatmapSetId);
            scan.Add(new(source, file, sha, metadata, Asset(metadata.AudioName, true),
                background, Asset(metadata.PreviewName, true), size, ticks, md5));
        }
        catch (Exception e) when (ScanBuilder.FileError(e))
        {
            if (e is IOException) scan.Incomplete(file.Path, e.Message);
            else scan.Error(file, e.Message);
        }
    }

    internal static (ChartMetadata?, string, string?) Parse(Stream input, int length, string extension,
        CancellationToken token)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            var bytes = buffer.AsSpan(0, length);
            for (int pos = 0; pos < length; pos += 65536)
            {
                token.ThrowIfCancellationRequested();
                input.ReadExactly(bytes.Slice(pos, Math.Min(length - pos, 65536)));
            }
            if (input.ReadByte() != -1) throw new InvalidDataException("Chart size changed during scan.");
            var metadata = ChartReader.Read(bytes, extension, token);
            // MD5 is osu!'s collection lookup key. SHA-256 remains the content identity.
            return (metadata, metadata == null ? "" : Convert.ToHexString(SHA256.HashData(bytes)),
                metadata == null || metadata.Format == ChartFormat.Bms ? null : Convert.ToHexString(MD5.HashData(bytes)));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
