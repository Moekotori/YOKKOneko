namespace YokkoNeko.Library;

internal sealed class ScanBuilder(IProgress<ScanProgress>? progress, HashSet<string>? changes = null, bool readFiles = false)
{
    private List<IndexedChart> charts = [];
    private IReadOnlyList<IndexedChart>? previousCharts;
    private HashSet<IndexedChart>? replaced;
    private readonly List<ScanIssue> issues = [];
    private readonly List<LibraryFile> skipped = [];
    private readonly List<BeatmapSet> unchangedSets = [];
    private int examined, reused, unsupported;
    private bool complete = true;
    public CollectionIndex Collections { get; } = new();
    public StableDatabase? Stable { get; set; }
    private HashSet<string>? coverFiles;
    public void PrepareCovers(CancellationToken token) => coverFiles = Stable?.ListCovers(token);
    private readonly Dictionary<int, LibraryFile?> thumbnails = [];
    // One filesystem probe per set in this worker. Cache misses too, but never
    // retain them across refreshes when stable may have written a new thumbnail.
    public LibraryFile? StableCover(int? setId)
    {
        if (Stable == null || setId is not > 0) return null;
        if (!thumbnails.TryGetValue(setId.Value, out var file))
            thumbnails[setId.Value] = file = Stable.Cover(setId, coverFiles);
        return file;
    }
    public bool ForceRead(string path) => readFiles || changes?.Contains(path) == true;
    public ScanBuilder Worker() => new(null, changes, readFiles) { Stable = Stable, coverFiles = coverFiles };

    private ScanProgress Status => new(examined, charts.Count, reused, unsupported, issues.Count);

    public void Merge(ScanBuilder batch)
    {
        int before = examined;
        charts.AddRange(batch.charts);
        issues.AddRange(batch.issues);
        skipped.AddRange(batch.skipped);
        complete &= batch.complete;
        examined += batch.examined;
        reused += batch.reused;
        unsupported += batch.unsupported;
        if (examined / 128 != before / 128) ReportBatch();
    }

    public void Reuse() => reused++;
    public void KeepOrder(IReadOnlyList<IndexedChart> previous, HashSet<IndexedChart> removed)
    {
        previousCharts = previous;
        if (removed.Count != 0) replaced = removed;
    }

    public void Keep(BeatmapSet set)
    {
        unchangedSets.Add(set);
        reused += set.Difficulties.Count;
        examined += set.Difficulties.Count;
    }
    public void Skip(LibraryFile? file = null)
    {
        if (file != null) skipped.Add(file);
        unsupported++;
        Advance();
    }
    public void Add(IndexedChart chart) { charts.Add(StableDatabase.Apply(chart, Stable)); Advance(); }
    public void Error(LibraryFile file, string message) { Warning(file, message); Advance(); }
    public void Warning(LibraryFile file, string message) => issues.Add(new(file, message));

    public void Incomplete(string path, string message)
    {
        complete = false;
        Warning(new(path), message);
    }

    private void Advance()
    {
        if (++examined % 128 == 0) ReportBatch();
    }

    private void ReportBatch()
    {
        ReportProgress();
        if (progress is OpeningScan opening) opening.Offer(charts, Stable != null);
    }

    public void ReportProgress() => progress?.Report(Status);

    public ScanResult Finish(CancellationToken token)
    {
        // Only group newly scanned charts. Unchanged difficulties and set objects
        // stay shared with the previous snapshot.
        var sets = BeatmapSet.Group(charts, unchangedSets, Stable != null, token);
        charts = ScanOrder.Merge(previousCharts, charts, static (a, b) =>
        {
            int order = ScanOrder.CompareFile(a.File, b.File);
            return order != 0 ? order : a.Metadata.DifficultyIndex.CompareTo(b.Metadata.DifficultyIndex);
        }, token, replaced);
        // Worker completion order must not turn an unchanged folder into a new snapshot.
        if (skipped.Count > 1) skipped.Sort(ScanOrder.CompareFile);
        if (issues.Count > 1) issues.Sort(static (a, b) =>
        {
            int order = ScanOrder.CompareFile(a.File, b.File);
            return order != 0 ? order : string.CompareOrdinal(a.Reason, b.Reason);
        });
        var collections = Collections.Bind(charts, token);
        ReportProgress();
        return new(charts.AsReadOnly(), issues.AsReadOnly(), Status, complete)
        {
            Sets = sets, Collections = collections, SkippedFiles = skipped.AsReadOnly(),
            Stable = Stable, StableSync = Stable?.Compare(charts)
        };
    }

    public static bool FileError(Exception e) => e is IOException or UnauthorizedAccessException
        or InvalidDataException or ArgumentException or NotSupportedException;
}
