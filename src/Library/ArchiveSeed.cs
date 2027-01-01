namespace YokkoNeko.Library;

// A complete archive is a single filesystem object. Its members, audio and covers
// have no external dependencies. Never take this shortcut for a partially read ZIP.
internal sealed class ArchiveSeed
{
    private readonly Dictionary<string, (int Start, int Count)> ranges = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<IndexedChart> charts;

    public ArchiveSeed(ScanResult previous, HashSet<string>? changes, CancellationToken token)
    {
        charts = previous.Charts;
        if (!previous.IsComplete || previous.ResolvedPath == null) return;
        for (int i = 0; i < charts.Count;)
        {
            token.ThrowIfCancellationRequested();
            int start = i++;
            if (charts[start].File.Entry == null) continue;
            // ScanBuilder orders all difficulties by their physical file first.
            string path = charts[start].File.Path;
            bool current = !ChartIndexer.NeedsFormatScan(charts[start]);
            while (i < charts.Count && charts[i].File.Path == path)
            {
                if (ChartIndexer.NeedsFormatScan(charts[i])) current = false;
                i++;
            }
            if (previous.RefreshZipMembers && path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
            if (current && changes?.Contains(path) != true) ranges[path] = (start, i - start);
        }
        foreach (var issue in previous.Issues) ranges.Remove(issue.File.Path);
        foreach (var file in previous.SkippedFiles) ranges.Remove(file.Path);
    }

    public bool Contains(string path) => ranges.ContainsKey(path);

    public bool TryReuse(FileInfo file, ScanBuilder scan, CancellationToken token)
    {
        if (!ranges.TryGetValue(file.FullName, out var range)) return false;
        var first = charts[range.Start];
        if (first.FileSize != file.Length || first.LastWriteUtcTicks != file.LastWriteTimeUtc.Ticks) return false;
        for (int i = range.Start; i < range.Start + range.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            scan.Reuse();
            scan.Add(charts[i]);
        }
        return true;
    }
}
