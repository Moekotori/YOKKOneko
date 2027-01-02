using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

internal sealed class ChartIndexer(ScanBuilder scan, CancellationToken token,
    Dictionary<LibraryFile, IndexedChart>? shared = null,
    Dictionary<LibraryFile, List<IndexedChart>>? sharedExtras = null)
{
    public const int MaxChartBytes = 16 * 1024 * 1024;
    private readonly Dictionary<LibraryFile, IndexedChart> cache = shared ?? new();
    private readonly Dictionary<LibraryFile, List<IndexedChart>> extras = sharedExtras ?? new();
    private ArchiveSeed? archives;

    // All seeding finishes before a folder walk starts. Workers only read this table.
    public ChartIndexer ForWorker(ScanBuilder worker) => new(worker, token, cache, extras) { archives = archives };

    public bool ReusePackage(FileInfo file) => archives?.TryReuse(file, scan, token) == true;

    internal static bool NeedsFormatScan(IndexedChart chart) => chart.NeedsFormatRefresh ||
        chart.Metadata is { Format: ChartFormat.Bms } m &&
        (m.BmsRank == null || m.HasBmsSamples == null || m.BmsDifficulty == null || m.BmsMd5 == null);

    public void SeedChart(IndexedChart chart, ScanResult previous, HashSet<string>? changes)
    {
        if (chart.File.Entry != null)
        {
            // A sibling edit can revisit a whole pack folder. Share the same
            // package shortcut with the full walk, and skip this pass for loose files.
            archives ??= new(previous, changes, token);
            if (archives.Contains(chart.File.Path)) return;
        }
        // Database summaries belong to the current stable/Realm reader. In particular,
        // don't let a disappeared osu!.db leave a cached MD5-only row in a local scan.
        if (chart.Sha256 == null || chart.Source == ChartSource.Lazer) return;
        if (NeedsFormatScan(chart)) return;
        // Simfiles have their own revision tag. Routine steps have no single-player replay key.
        if (chart.Metadata is { ReplayKey: null, Format: ChartFormat.Malody or ChartFormat.Quaver })
            return;
        if (changes?.Contains(chart.File.Path) == true || cache.TryAdd(chart.File, chart)) return;
        if (!extras.TryGetValue(chart.File, out var more)) extras[chart.File] = more = [];
        more.Add(chart);
    }

    public void Seed(ScanResult? previous, HashSet<string>? changes)
    {
        if (previous == null) return;
        var errors = previous.Issues.Select(i => i.File).ToHashSet();
        foreach (var chart in previous.Charts)
        {
            token.ThrowIfCancellationRequested();
            if (!errors.Contains(chart.File)) SeedChart(chart, previous, changes);
        }
    }

    public void ReadChart(ChartSource source, LibraryFile file, FileInfo container, string extension,
        ZipArchiveEntry? member, Func<string, LibraryFile?> resolve, Func<LibraryFile?> singleTrack,
        string? selectedStoryboard = null)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            long size = container.Length, ticks = container.LastWriteTimeUtc.Ticks;
            var row = source == ChartSource.Local ? scan.Stable?.Find(file.Path, ticks) : null;
            cache.TryGetValue(file, out var old);
            // Stable can register a new checksum even after a same-size copy that
            // preserved the timestamp. Resolve conflicting hashes from the file.
            bool conflict = old?.OsuMd5 != null && row != null &&
                !row.Md5.Equals(old.OsuMd5, StringComparison.OrdinalIgnoreCase);
            if (!conflict && old != null && old.FileSize == size &&
                old.LastWriteUtcTicks == ticks && old.Source == source)
            {
                Reuse(old);
                if (extras.TryGetValue(file, out var more))
                    foreach (var sibling in more) Reuse(sibling);
            }
            else if (!conflict && row != null && size is > 0 and <= MaxChartBytes && !scan.ForceRead(file.Path))
            {
                Add(row.Metadata, null, row.Md5);
            }
            else
            {
                long length = member?.Length ?? size;
                if (length is <= 0 or > MaxChartBytes) throw new InvalidDataException("issue.library.chart_size");
                using var stream = member?.Open() ?? container.OpenRead();
                var (difficulties, sha, md5) = Parse(stream, (int)length, extension, token,
                    reason => scan.Warning(file, reason), file.Entry ?? file.Path);
                if (difficulties.Count == 0) scan.Skip(file);
                foreach (var metadata in difficulties) Add(metadata, sha, md5);
            }

            void Reuse(IndexedChart previous)
            {
                scan.Reuse();
                Add(previous.Metadata, previous.Sha256, previous.OsuMd5);
            }

            void Add(ChartMetadata metadata, string? sha, string? md5)
            {
                token.ThrowIfCancellationRequested();
                LibraryFile? Asset(string? raw, bool audio = false)
                {
                    if (LibraryPaths.RelativeName(raw) is not { } name) return null;
                    var found = resolve(name);
                    if (found == null && audio && metadata.Format is ChartFormat.Bms or ChartFormat.Etterna or ChartFormat.Djmax)
                    {
                        foreach (string ext in new[] { ".ogg", ".wav", ".mp3", ".flac" })
                            if (resolve(Path.ChangeExtension(name, ext)) is { } alternative) return alternative;
                    }
                    return found;
                }

                var background = metadata.BackgroundName is { } name && BgaMedia.IsVideo(name)
                    ? null : Asset(metadata.BackgroundName);
                if (source == ChartSource.Local && metadata.Osu != null)
                    background ??= scan.StableCover(metadata.BeatmapSetId);
                if (background == null && metadata.Osu != null && sha != null &&
                    string.IsNullOrWhiteSpace(metadata.BackgroundName))
                    background = OsuCover.Find(resolve);
                var track = Asset(metadata.AudioName, true);
                if (metadata.Format == ChartFormat.Etterna && !metadata.SimfileSampleTrack &&
                    string.IsNullOrWhiteSpace(metadata.AudioName))
                    track = singleTrack();
                if (metadata.Format == ChartFormat.O2Jam)
                {
                    string stem = Path.GetFileNameWithoutExtension(file.Entry ?? file.Path);
                    // An explicit full mix works even for a bank this reader cannot open.
                    track = Asset(stem + ".ogg") ?? Asset(stem + ".wav") ?? Asset(stem + ".mp3")
                        ?? track ?? Asset(stem + ".ojm");
                    background = metadata.BackgroundName != null ? file : Asset(stem + ".jpg") ?? Asset(stem + ".png");
                }
                if (metadata.Format == ChartFormat.Djmax)
                {
                    track ??= Asset(metadata.Title + ".ogg", true) ?? singleTrack();
                    background = Asset(metadata.Title + ".jpg") ?? Asset(metadata.Title + ".png") ?? Asset("cover.jpg") ?? Asset("cover.png");
                }
                var preview = Asset(metadata.PreviewName, true);
                if (metadata.Format is ChartFormat.Bms or ChartFormat.Djmax && preview == null)
                    preview = Asset("preview.ogg", true);
                scan.Add(new(source, file, sha, metadata, track, background,
                    preview, size, ticks, md5) { SelectedStoryboard = selectedStoryboard });
            }
        }
        catch (Exception e) when (ScanBuilder.FileError(e))
        {
            if (e is IOException) scan.Incomplete(file.Path, Runtime.FailureReason.Describe(e));
            else scan.Error(file, Runtime.FailureReason.Describe(e));
        }
    }

    internal static (IReadOnlyList<ChartMetadata>, string, string?) Parse(Stream input, int length, string extension,
        CancellationToken token, Action<string>? warning = null, string? fileName = null)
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
            if (input.ReadByte() != -1) throw new InvalidDataException("issue.library.scanning");
            var metadata = ChartReader.ReadAll(bytes, extension, token, warning, fileName);
            // MD5 is osu!'s collection lookup key. SHA-256 remains the content identity.
            return (metadata, metadata.Count == 0 ? "" : Convert.ToHexString(SHA256.HashData(bytes)),
                metadata.Count == 0 || metadata[0].Osu == null ? null : Convert.ToHexString(MD5.HashData(bytes)));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
