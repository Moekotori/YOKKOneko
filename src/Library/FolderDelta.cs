namespace YokkoNeko.Library;

// A changed audio file also affects every difficulty that references it. Revisit its
// containing set, keeping unrelated directories entirely out of the I/O path.
internal static class FolderDelta
{
    public static bool TryApply(string root, ScanResult? previous, HashSet<string>? changes,
        FolderSource source, ChartIndexer index, ScanBuilder scan, CancellationToken token,
        HashSet<string>? previewFolders = null)
    {
        if (previous is not { IsComplete: true } || previous.ResolvedPath != root ||
            changes == null || !Directory.Exists(root)) return false;

        var folders = previewFolders ?? new HashSet<string>(changes.Comparer);
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        string? Folder(string path)
        {
            if (!path.StartsWith(prefix, OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return null;
            int end = path.IndexOf(Path.DirectorySeparatorChar, prefix.Length);
            return end < 0 ? path : path[..end];
        }
        HashSet<int>? covers = null;
        foreach (string path in changes)
        {
            if (changes.Comparer.Equals(path, previous.CollectionPath)) continue;
            if (scan.Stable != null && scan.Stable.IsCoverChange(path, out int id))
            {
                if (id > 0) (covers ??= []).Add(id);
                continue;
            }
            var folder = Folder(path);
            if (folder == null) return false;
            if (folder == path && !path.EndsWith(".osz", StringComparison.OrdinalIgnoreCase) &&
                (File.Exists(path) || !Directory.Exists(path) && Path.HasExtension(path))) return false;
            folders.Add(folder);
        }
        if (covers != null)
            foreach (var chart in previous.Charts)
            {
                token.ThrowIfCancellationRequested();
                if (chart.Source != ChartSource.Local || chart.Metadata.BeatmapSetId is not int id ||
                    !covers.Contains(id)) continue;
                var folder = Folder(chart.File.Path);
                if (folder == null || folder == chart.File.Path) return false;
                folders.Add(folder);
            }
        // A database-only notification can invalidate a summary or change its audio
        // reference. Revisit just those folders.
        if (previous.Stable != scan.Stable)
        {
            // A newly registered folder has no chart in the previous snapshot.
            // Only use the database to locate it. The walk still checks the files.
            if (scan.Stable != null)
            {
                if (previous.Stable == null && previewFolders == null) return false;
                foreach (string path in scan.Stable.AddedPaths(previous, token))
                {
                    token.ThrowIfCancellationRequested();
                    string? folder = Folder(path);
                    if (folder == null || folder == path) return false;
                    folders.Add(folder);
                }
            }
            foreach (var chart in previous.Charts)
            {
                token.ThrowIfCancellationRequested();
                if (chart.Source != ChartSource.Local || chart.OsuMd5 == null) continue;
                var row = scan.Stable?.Find(chart.File.Path, chart.LastWriteUtcTicks);
                if (chart.Sha256 != null && (row == null ||
                    row.Md5.Equals(chart.OsuMd5, StringComparison.OrdinalIgnoreCase))) continue;
                if (row != null && row.Md5.Equals(chart.OsuMd5, StringComparison.OrdinalIgnoreCase) &&
                    row.Metadata.AudioName == chart.Metadata.AudioName &&
                    row.Metadata.BeatmapSetId == chart.Metadata.BeatmapSetId &&
                    (row.Metadata == chart.Metadata || File.Exists(chart.File.Path))) continue;
                string? folder = Folder(chart.File.Path);
                if (folder == null || folder == chart.File.Path) return false;
                folders.Add(folder);
            }
        }
        // A mass move is handled by the parallel walk. Don't do it twice.
        if (previewFolders != null && folders.Count is 0 or > 256) return false;
        bool Changed(string path)
        {
            // Most events touch one set. Avoid allocating a substring for every
            // unrelated set in the library, but keep hashed lookup for bulk imports.
            if (folders.Count > 4) return Folder(path) is { } folder && folders.Contains(folder);
            foreach (string candidate in folders)
                if (path.Length >= candidate.Length &&
                    (path.Length == candidate.Length || path[candidate.Length] == Path.DirectorySeparatorChar) &&
                    path.StartsWith(candidate, OperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return true;
            return false;
        }
        var replaced = new HashSet<IndexedChart>(ReferenceEqualityComparer.Instance);
        var errors = previous.Issues.Select(issue => issue.File).ToHashSet();
        bool sameGrouping = (previous.Stable == null) == (scan.Stable == null);
        foreach (var set in previous.Sets)
        {
            token.ThrowIfCancellationRequested();
            if (Changed(set.Difficulties[0].File.Path))
            {
                foreach (var chart in set.Difficulties)
                {
                    replaced.Add(chart);
                    if (!errors.Contains(chart.File)) index.SeedChart(chart, previous, changes);
                }
            }
            else if (previous.Stable != scan.Stable)
            {
                // Stable rewrites its whole database on import. Keep the sorted
                // group and its chart references when every difficulty survived.
                if (sameGrouping && Unchanged(set, scan.Stable))
                {
                    scan.Keep(set);
                    continue;
                }
                foreach (var chart in set.Difficulties)
                {
                    if (sameGrouping) replaced.Add(chart);
                    scan.Reuse();
                    scan.Add(chart);
                }
            }
            else scan.Keep(set);
        }
        if (sameGrouping) scan.KeepOrder(previous.Charts, replaced);
        foreach (var skipped in previous.SkippedFiles)
            if (!Changed(skipped.Path)) scan.Skip(skipped);
        foreach (var issue in previous.Issues)
            if (!Changed(issue.File.Path) && issue.File.Path != previous.CollectionPath &&
                !Path.GetFileName(issue.File.Path).Equals("osu!.db", StringComparison.OrdinalIgnoreCase))
                scan.Warning(issue.File, issue.Reason);
        foreach (string folder in folders)
        {
            token.ThrowIfCancellationRequested();
            if (folder.EndsWith(".osz", StringComparison.OrdinalIgnoreCase) && File.Exists(folder))
            {
                var package = new FileInfo(folder);
                if ((package.Attributes & FileAttributes.ReparsePoint) == 0)
                    source.Visit(package, new(root));
                continue;
            }
            if (!Directory.Exists(folder)) continue;
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0) source.Walk(folder);
        }
        return true;
    }

    private static bool Unchanged(BeatmapSet set, StableDatabase? database)
    {
        foreach (var chart in set.Difficulties)
            if (!ReferenceEquals(StableDatabase.Apply(chart, database), chart)) return false;
        return true;
    }
}
