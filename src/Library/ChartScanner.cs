namespace YokkoNeko.Library;

public static class ChartScanner
{
    public static Task<ScanResult> ScanAsync(string path, ScanResult? previous = null,
        IProgress<ScanProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Task.Run(() => Run(path, previous, progress, cancellationToken), cancellationToken);
    }

    internal static ScanResult Run(string path, ScanResult? previous, IProgress<ScanProgress>? progress,
        CancellationToken token, HashSet<string>? changes = null, bool requireLazer = false, bool readFiles = false)
    {
        var scan = new ScanBuilder(progress, changes, readFiles);
        string? database = null;
        string? root = null, collection = null;
        try
        {
            root = LibraryPaths.ResolveRoot(path);
            if (File.Exists(root))
            {
                root = ArchiveVolumes.Primary(root);
                if (!File.Exists(root)) throw new InvalidDataException("issue.archive.volume");
            }
            if (progress is OpeningScan opening) opening.Root = root;
            if (LibraryPaths.IsLazerDatabase(root))
            {
                database = root;
                if (File.Exists(root)) LazerLibrary.Read(root, scan, token,
                    LazerDelta.Create(root, previous, changes, token));
                else scan.Incomplete(root, "issue.lazer.missing");
            }
            else if (requireLazer) scan.Incomplete(path, "issue.lazer.missing");
            else
            {
                var index = new ChartIndexer(scan, token);
                var source = new FolderSource(index, scan, token);
                if (root.EndsWith(".osb", StringComparison.OrdinalIgnoreCase) && !Directory.Exists(root))
                {
                    if (!File.Exists(root)) scan.Incomplete(root, "issue.library.story_missing");
                    else source.ReadStoryboard(root);
                }
                else if (!File.Exists(root))
                {
                    string selected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
                    string owner = LibraryPaths.CollectionOwner(selected, root);
                    string stableDb = Path.Combine(owner, "osu!.db");
                    collection = Path.Combine(owner, "collection.db");
                    scan.Stable = StableDatabase.Load(stableDb, root, previous, changes, scan, token);
                    changes?.Remove(stableDb);
                    if (!FolderDelta.TryApply(root, previous, changes, source, index, scan, token))
                    {
                        if (progress is StableCatchUp early && previous != null && scan.Stable != null)
                            early.Offer(root, collection, scan.Stable, previous, token);
                        index.Seed(previous, changes);
                        source.Walk(root, parallel: true);
                    }
                    scan.Collections.ReadStable(collection, token);
                }
                else
                {
                    index.Seed(previous, changes);
                    if (!source.Visit(new(root), new(Path.GetDirectoryName(root)!)))
                        scan.Incomplete(root, "issue.library.unsupported");
                }
            }
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException)
        {
            scan.Incomplete(collection ?? path, Runtime.FailureReason.Describe(e));
        }

        token.ThrowIfCancellationRequested();
        var result = scan.Finish(token);
        token.ThrowIfCancellationRequested();
        return result with { LazerDatabase = database, ResolvedPath = root, CollectionPath = collection };
    }
}
