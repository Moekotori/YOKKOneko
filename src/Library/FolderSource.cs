using System.IO.Enumeration;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

internal sealed class FolderSource(ChartIndexer index, ScanBuilder scan, CancellationToken token)
{
    public void Walk(string root, bool parallel = false)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new(root));
        while (pending.TryPop(out var directory))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var assets = new LocalAssets(directory.FullName);
                // Skip sample packs, video and artwork before materialising paths or FileInfo objects.
                var entries = new FileSystemEnumerable<FileSystemInfo>(directory.FullName,
                    static (ref FileSystemEntry entry) => entry.ToFileSystemInfo(),
                    new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false })
                {
                    ShouldIncludePredicate = static (ref FileSystemEntry entry) =>
                        entry.IsDirectory || IsChart(Path.GetExtension(entry.FileName))
                };
                foreach (var item in entries)
                {
                    token.ThrowIfCancellationRequested();
                    if (item is DirectoryInfo child) pending.Push(child);
                    else Visit((FileInfo)item, assets);
                }
                if (parallel && pending.Count >= 16)
                {
                    WalkSets(pending);
                    return;
                }
                parallel = false;
            }
            catch (Exception e) when (ScanBuilder.FileError(e))
            {
                scan.Incomplete(directory.FullName, e.Message);
            }
        }
    }

    private void WalkSets(Stack<DirectoryInfo> folders)
    {
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4),
            CancellationToken = token
        };
        Parallel.ForEach(folders.Chunk(16), options, batch =>
        {
            var worker = scan.Worker();
            var source = new FolderSource(index.ForWorker(worker), worker, token);
            foreach (var directory in batch) source.Walk(directory.FullName);
            lock (scan) scan.Merge(worker);
        });
    }

    private static bool IsChart(ReadOnlySpan<char> extension) =>
        extension.Equals(".osu", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".osz", StringComparison.OrdinalIgnoreCase) || ChartReader.IsBms(extension);

    public bool Visit(FileInfo file, LocalAssets assets)
    {
        string ext = file.Extension;
        if (ext.Equals(".osz", StringComparison.OrdinalIgnoreCase))
            OszSource.Read(file, index, scan, token);
        else if (ChartReader.IsBms(ext) || ext.Equals(".osu", StringComparison.OrdinalIgnoreCase))
            index.ReadChart(ChartSource.Local, new(file.FullName), file, ext, null, assets.Resolve);
        else return false;
        return true;
    }

    // Share resource lookups across difficulties, only until we leave this folder.
    internal sealed class LocalAssets(string directory)
    {
        private readonly Dictionary<string, LibraryFile?> cache =
            new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        public LibraryFile? Resolve(string name)
        {
            if (!cache.TryGetValue(name, out var file))
                cache[name] = file = LibraryPaths.LocalAsset(directory, name);
            return file;
        }
    }
}
