using YokkoNeko.Core;

namespace YokkoNeko.Library;

public enum ChartSource { Local, Osz, Lazer, Archive }

// For a ZIP of map sets, Container locates the inner package and Entry its original member.
public sealed record LibraryFile(string Path, string? Entry = null)
{
    public string? Container { get; init; }
}

public sealed record IndexedChart(
    ChartSource Source,
    LibraryFile File,
    string? Sha256,
    ChartMetadata Metadata,
    LibraryFile? Audio,
    LibraryFile? Background,
    LibraryFile? Preview,
    long FileSize,
    long LastWriteUtcTicks,
    string? OsuMd5 = null,
    Guid? LazerSetId = null)
{
    internal string Extension => Source == ChartSource.Lazer ? ".osu" : Path.GetExtension(File.Entry ?? File.Path);
    // Snapshot-local only, never serialized into a source index.
    internal LibraryFile[]? BmsBanks { get; init; }
    internal string? LazerDatabase { get; init; }
    internal string? SelectedStoryboard { get; init; }
    internal bool NeedsFormatRefresh { get; init; }
    internal bool UsesOjm => Metadata.Format == ChartFormat.O2Jam && Audio != null && !PlayFiles.SupportsTrack(this);
    internal bool UsesSampleTrack => UsesOjm || Metadata.SimfileSampleTrack || Metadata.Format == ChartFormat.Bms ||
        Metadata.Format == ChartFormat.Djmax && Metadata.AudioName != null;
    public string FormatName => Metadata.Format switch
    {
        ChartFormat.OsuMania => "osu!mania",
        ChartFormat.Malody => "Malody",
        ChartFormat.Quaver => "Quaver",
        ChartFormat.Etterna => "Etterna",
        ChartFormat.Djmax => "DJMAX",
        ChartFormat.Bms when Extension.Equals(".pms", StringComparison.OrdinalIgnoreCase) => "PMS",
        ChartFormat.Bms => Extension.Equals(".bmson", StringComparison.OrdinalIgnoreCase) ? "BMSON" : "BMS",
        _ => Metadata.Format.ToString()
    };
}

public sealed record ScanIssue(LibraryFile File, string Reason);
public sealed record StableSyncStats(int MatchedPaths, int MissingPaths, int UnusableEntries,
    int AdditionalFiles, int DatabaseSummaries);
public readonly record struct ScanProgress(int Examined, int Indexed, int Reused, int Unsupported, int Errors);
public sealed record ScanResult(IReadOnlyList<IndexedChart> Charts, IReadOnlyList<ScanIssue> Issues,
    ScanProgress Progress, bool IsComplete)
{
    internal bool IsOpening { get; init; }
    internal bool RefreshZipMembers { get; init; }
    internal Index.IndexBasis? CacheBasis { get; init; }
    internal bool IsOffline { get; init; }
    internal string? LazerDatabase { get; init; }
    internal string? ResolvedPath { get; init; }
    internal string? CollectionPath { get; init; }
    internal StableDatabase? Stable { get; init; }
    public int? StableDatabaseVersion => Stable?.Version;
    public int? StableDatabaseEntries => Stable?.EntryCount;
    public StableSyncStats? StableSync { get; internal init; }
    public IReadOnlyList<LibraryFile> SkippedFiles { get; internal init; } = [];
    public IReadOnlyList<BeatmapSet> Sets { get; internal init; } = [];
    public IReadOnlyList<OsuCollection> Collections { get; internal init; } = [];
}
