namespace YokkoNeko.Library;

// A changed audio file also affects every difficulty that references it. Revisit its
// containing set, keeping unrelated directories entirely out of the I/O path.
internal static class FolderDelta
{
    public static bool TryApply(string root, ScanResult? previous, HashSet<string>? changes,
        FolderSource source, ChartIndexer index, ScanBuilder scan, CancellationToken token)
    {
        if (previous is not { IsComplete: true } || previous.ResolvedPath != root ||
            changes == null || !Directory.Exists(root)) return false;

        var folders = new HashSet<string>(changes.Comparer);
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        string? Folder(string path)
        {
            if (!path.StartsWith(prefix, OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return null;
            int end = path.IndexOf(Path.DirectorySeparatorChar, prefix.Length);
            return end < 0 ? path : path[..end];
        }
        foreach (string path in changes)
        {
            if (changes.Comparer.Equals(path, previous.CollectionPath)) continue;
            var folder = Folder(path);
            if (folder == null || folder == path && File.Exists(path)) return false;
            if (folder == path && !Directory.Exists(path) && Path.HasExtension(path)) return false;
            folders.Add(folder);
        }
        // A database-only notification can invalidate a summary or change its audio
        // reference. Revisit just those folders. Rating/offset edits need no file I/O.
        if (previous.Stable != scan.Stable)
        {
            foreach (var chart in previous.Charts)
            {
                token.ThrowIfCancellationRequested();
                if (chart.Sha256 != null) continue;
                var row = scan.Stable?.Find(chart.File.Path, chart.LastWriteUtcTicks);
                if (row != null && row.Md5.Equals(chart.OsuMd5, StringComparison.OrdinalIgnoreCase) &&
                    row.Metadata.AudioName == chart.Metadata.AudioName &&
                    row.Metadata.BeatmapSetId == chart.Metadata.BeatmapSetId) continue;
                string? folder = Folder(chart.File.Path);
                if (folder == null || folder == chart.File.Path) return false;
                folders.Add(folder);
            }
        }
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
                foreach (var chart in set.Difficulties)
                {
                    scan.Reuse();
                    scan.Add(chart);
                }
            }
            else scan.Keep(set);
        }
        if (previous.Stable == scan.Stable) scan.KeepOrder(previous.Charts, replaced);
        foreach (var skipped in previous.SkippedFiles)
            if (!Changed(skipped.Path)) scan.Skip(skipped);
        foreach (var issue in previous.Issues)
            if (!Changed(issue.File.Path) && issue.File.Path != previous.CollectionPath &&
                !Path.GetFileName(issue.File.Path).Equals("osu!.db", StringComparison.OrdinalIgnoreCase))
                scan.Warning(issue.File, issue.Reason);
        foreach (string folder in folders)
        {
            if (!Directory.Exists(folder)) continue;
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0) source.Walk(folder);
        }
        return true;
    }
}
