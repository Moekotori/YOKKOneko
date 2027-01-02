using YokkoNeko.Library.Index;

namespace YokkoNeko.Library;

// A cached library is already on screen. Reconcile new database paths and top-level
// packs before the exhaustive walk reaches thousands of unrelated directories.
internal sealed class StableCatchUp(IProgress<ScanProgress>? progress, Action<ScanResult> publish)
    : IProgress<ScanProgress>
{
    public void Report(ScanProgress value) => progress?.Report(value);

    public void Offer(string root, string collection, StableDatabase database, ScanResult cached,
        CancellationToken token)
    {
        if (!cached.IsComplete || cached.ResolvedPath != root || cached.CollectionPath != collection ||
            cached.LazerDatabase != null) return;
        try
        {
            var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            var known = new HashSet<string>(comparer);
            var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
            foreach (var set in cached.Sets)
            {
                token.ThrowIfCancellationRequested();
                string path = set.Difficulties[0].File.Path;
                if (!path.StartsWith(prefix, StringComparison.Ordinal)) return;
                int end = path.IndexOf(Path.DirectorySeparatorChar, prefix.Length);
                if (end >= 0) known.Add(path[..end]);
            }
            var folders = new HashSet<string>(comparer);
            foreach (string path in Directory.EnumerateDirectories(root, "*",
                new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false }))
            {
                token.ThrowIfCancellationRequested();
                if (!known.Remove(path)) folders.Add(path);
            }
            folders.UnionWith(known);
            var batch = new ScanBuilder(null) { Stable = database };
            var index = new ChartIndexer(batch, token);
            if (!FolderDelta.TryApply(root, cached, new(comparer), new(index, batch, token), index, batch,
                token, folders)) return;
            batch.Collections.ReadStable(collection, token);
            var result = batch.Finish(token) with
            {
                ResolvedPath = root, CollectionPath = collection, RefreshZipMembers = cached.RefreshZipMembers
            };
            if (!result.IsComplete || IndexSnapshot.Same(cached, result, token)) return;
            // Never persist a provisional result or make it the next verification seed.
            publish(result with { IsComplete = false });
        }
        catch (Exception error) when (ScanBuilder.FileError(error) || error is FormatException)
        {
            // The normal scan will report any remaining I/O or collection errors.
        }
    }
}
