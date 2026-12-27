using System.Text;
using YokkoNeko.Core;

namespace YokkoNeko.Library;

// osu!.db is a cache. Never use it to resurrect deleted files or apply old
// stars/offsets to a locally edited difficulty with a different checksum.
internal sealed class StableDatabase
{
    private readonly Dictionary<string, StableBeatmap> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StableRow> rows = new(OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private readonly string songs;
    private readonly string covers;
    private readonly string path;
    private readonly long length;
    private readonly long modified;
    public int Version { get; }
    public int EntryCount { get; }

    private StableDatabase(FileInfo file, string root, ScanResult? seed, ScanBuilder scan, CancellationToken token)
    {
        songs = root;
        covers = Path.Combine(file.DirectoryName!, "Data", "bt");
        path = file.FullName;
        length = file.Length;
        modified = file.LastWriteTimeUtc.Ticks;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            131072, FileOptions.SequentialScan);
        using var input = new BinaryReader(stream, Encoding.UTF8);
        Version = input.ReadInt32();
        if (Version is < 20070101 or > 29991231) throw new InvalidDataException("issue.stable.version");
        StableReader.Skip(input, 13); // folder count, account flag and date
        StableReader.SkipString(input);
        EntryCount = StableReader.Count(input, 5_000_000);
        // The cached picker already owns most of these immutable objects. Still read
        // every database field: stars and offsets can change without changing the .osu.
        var capacity = Math.Min(seed?.Charts.Count ?? 0, EntryCount);
        var summaries = new Dictionary<string, IndexedChart>(capacity, StringComparer.Ordinal);
        if (capacity > 0)
        {
            foreach (var chart in seed!.Charts)
            {
                token.ThrowIfCancellationRequested();
                if (chart is { Source: ChartSource.Local, Sha256: null, OsuMd5: not null })
                    summaries.TryAdd(chart.File.Path, chart);
            }
            entries.EnsureCapacity(summaries.Count);
            rows.EnsureCapacity(summaries.Count);
        }
        for (int i = 0; i < EntryCount; i++)
        {
            token.ThrowIfCancellationRequested();
            if (capacity > 0 && i % 256 == 0) scan.ReportProgress();
            if (StableReader.ReadEntry(input, Version) is not { } record) continue;
            var row = record.Row;
            if (LibraryPaths.RelativeName(record.Folder) is { } folder &&
                LibraryPaths.RelativeName(record.File) is { } name &&
                name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase))
            {
                string key = Path.Combine(songs, folder, name).Replace('/', Path.DirectorySeparatorChar);
                if (summaries.TryGetValue(key, out var old) && old.LastWriteUtcTicks == row.Modified &&
                    old.OsuMd5 == row.Md5 && old.Metadata == row.Metadata)
                {
                    key = old.File.Path;
                    row = new(row.Modified, old.OsuMd5, old.Metadata);
                }
                rows[key] = row;
            }
            entries[row.Md5] = row.Metadata.Osu!.Stable!;
        }
        input.ReadInt32(); // user permissions
        file.Refresh();
        if (!Matches(file)) throw new IOException("issue.stable.db_changed");
    }

    private bool Matches(FileInfo file) =>
        file.Exists && file.FullName == path && file.Length == length && file.LastWriteTimeUtc.Ticks == modified;

    public static StableDatabase? Load(string path, string root, ScanResult? seed, HashSet<string>? changes,
        ScanBuilder scan, CancellationToken token)
    {
        var file = new FileInfo(path);
        if (!file.Exists) return null;
        var previous = seed?.Stable;
        if (previous?.Matches(file) == true && previous.songs == root && changes?.Contains(path) != true) return previous;
        try
        {
            return new StableDatabase(file, root, seed, scan, token);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException)
        {
            if (previous != null && previous.path == path)
            {
                scan.Incomplete(path, Runtime.FailureReason.Describe(e));
                return previous;
            }
            scan.Warning(new(path), Runtime.FailureReason.Describe(e));
            return null;
        }
    }

    public static IndexedChart Apply(IndexedChart chart, StableDatabase? database)
    {
        if (chart.Source != ChartSource.Local || chart.OsuMd5 == null || chart.Metadata.Osu is not { } osu)
            return chart;
        var exact = database?.Find(chart.File.Path, chart.LastWriteUtcTicks);
        bool same = exact != null && exact.Md5.Equals(chart.OsuMd5, StringComparison.OrdinalIgnoreCase);
        if (same && chart.Sha256 == null && chart.Metadata != exact!.Metadata)
            return chart with { Metadata = exact.Metadata };
        var stable = same ? exact!.Metadata.Osu!.Stable : database?.entries.GetValueOrDefault(chart.OsuMd5);
        if (stable == osu.Stable) return chart;
        var metadata = chart.Metadata with { Osu = osu with { Stable = stable, StarRating = stable?.NoModStars } };
        return chart with { Metadata = metadata };
    }

    public StableSyncStats Compare(List<IndexedChart> charts)
    {
        int matched = 0, additional = 0, cached = 0;
        foreach (var chart in charts)
        {
            if (chart.Source != ChartSource.Local || chart.OsuMd5 == null) continue;
            if (rows.ContainsKey(chart.File.Path)) matched++;
            else additional++;
            if (chart.Sha256 == null) cached++;
        }
        return new(matched, rows.Count - matched, EntryCount - rows.Count, additional, cached);
    }

    public StableRow? Find(string name, long ticks) =>
        rows.TryGetValue(name, out var row) && row.Modified == ticks ? row : null;

    public LibraryFile? Cover(int? id)
    {
        if (id is not > 0) return null;
        string image = Path.Combine(covers, $"{id}l.jpg");
        return File.Exists(image) ? new(image) : null;
    }
}

internal sealed record StableRow(long Modified, string Md5, ChartMetadata Metadata);
