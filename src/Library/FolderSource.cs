using System.IO.Enumeration;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

internal sealed class FolderSource(ChartIndexer index, ScanBuilder scan, CancellationToken token)
{
    private readonly List<FileInfo> batchFiles = new(16);

    public void Walk(string root, bool parallel = false)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new(root));
        while (pending.TryPop(out var directory))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                batchFiles.Clear();
                var assets = new LocalAssets(directory.FullName);
                // Skip sample packs, video and artwork before materialising paths or FileInfo objects.
                var entries = new FileSystemEnumerable<FileSystemInfo>(directory.FullName,
                    static (ref FileSystemEntry entry) => entry.ToFileSystemInfo(),
                    new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false })
                {
                    ShouldIncludePredicate = assets.Include
                };
                foreach (var item in entries)
                {
                    token.ThrowIfCancellationRequested();
                    if (item is DirectoryInfo child) pending.Push(child);
                    else
                    {
                        batchFiles.Add((FileInfo)item);
                        if (batchFiles.Count == 32) VisitBatch(assets);
                    }
                }
                assets.Complete();
                VisitBatch(assets);
                if (parallel && pending.Count >= 16)
                {
                    WalkSets(pending);
                    return;
                }
                parallel = false;
            }
            catch (Exception e) when (ScanBuilder.FileError(e))
            {
                scan.Incomplete(directory.FullName, Runtime.FailureReason.Describe(e));
            }
        }
    }

    private void VisitBatch(LocalAssets assets)
    {
        foreach (var file in batchFiles) Visit(file, assets);
        batchFiles.Clear();
    }

    private void WalkSets(Stack<DirectoryInfo> folders)
    {
        if (folders.Count >= 256) scan.PrepareCovers(token);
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
        ChartReader.IsPlayableFormat(extension) || ChartArchive.IsPackage(extension);

    // An explicitly opened .osb is a set entry point, never a playable difficulty.
    // Limit the scan to sibling beatmaps and prefer a matching filename stem.
    public void ReadStoryboard(string path)
    {
        string directory = Path.GetDirectoryName(path)!;
        string stem = Path.GetFileNameWithoutExtension(path);
        var assets = new LocalAssets(directory);
        var maps = new List<FileInfo>();
        var matching = new List<FileInfo>();
        foreach (var map in new DirectoryInfo(directory).EnumerateFiles("*.osu", new EnumerationOptions
                 { AttributesToSkip = FileAttributes.ReparsePoint, MatchCasing = MatchCasing.CaseInsensitive }))
        {
            token.ThrowIfCancellationRequested();
            maps.Add(map);
            if (map.Name.StartsWith(stem + " [", StringComparison.OrdinalIgnoreCase) ||
                map.Name.Equals(stem + ".osu", StringComparison.OrdinalIgnoreCase)) matching.Add(map);
        }
        foreach (var map in matching.Count == 0 ? maps : matching)
            index.ReadChart(ChartSource.Local, new(map.FullName), map, map.Extension, null,
                assets.Resolve, assets.SingleTrack, Path.GetFileName(path));
        if (maps.Count == 0) scan.Warning(new(path), "issue.library.storyboard");
    }

    public bool Visit(FileInfo file, LocalAssets assets)
    {
        string ext = file.Extension;
        if (ChartArchive.IsPackage(ext) || ArchiveVolumes.IsNumbered(file.Name))
        {
            var primary = ArchiveVolumes.Primary(file.FullName);
            if (Selection.LibrarySources.Paths.Equals(primary, file.FullName))
                ChartArchive.Read(file, index, scan, token);
            else if (!File.Exists(primary)) scan.Warning(new(primary), "issue.archive.volume");
        }
        else if (ChartReader.IsPlayableFormat(ext))
            index.ReadChart(ChartSource.Local, new(file.FullName), file, ext, null, assets.Resolve, assets.SingleTrack);
        else return false;
        return true;
    }

    // Share resource lookups across difficulties, only until we leave this folder.
    internal sealed class LocalAssets(string directory)
    {
        private readonly Dictionary<string, LibraryFile?> cache =
            new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        private LibraryFile? track;
        private bool checkedTracks;
        private string? firstAudio, firstImage;
        private bool multiple, complete;

        // Directory enumeration already verified the entry type and excluded reparse
        // points. Remember just the common assets, never thousands of BMS sample names.
        public bool Include(ref FileSystemEntry entry)
        {
            if (entry.IsDirectory) return true;
            var extension = Path.GetExtension(entry.FileName);
            if (IsChart(extension) || extension.Length is >= 4 and <= 6 && char.IsAsciiDigit(extension[1]) &&
                ArchiveVolumes.IsNumbered(entry.FileName.ToString())) return true;
            if (!multiple && PlayFiles.IsAudioExtension(extension))
            {
                if (firstAudio == null) firstAudio = entry.FileName.ToString();
                else multiple = true;
            }
            else if (firstImage == null && (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".webp", StringComparison.OrdinalIgnoreCase)))
                firstImage = entry.FileName.ToString();
            return false;
        }

        public void Complete() => complete = true;

        public LibraryFile? SingleTrack()
        {
            if (complete) return !multiple && firstAudio != null ? Resolve(firstAudio) : null;
            if (checkedTracks) return track;
            checkedTracks = true;
            var tracks = Directory.EnumerateFiles(directory).Where(PlayFiles.IsAudio)
                .Select(f => Resolve(Path.GetFileName(f))).Where(f => f != null).Take(2).ToArray();
            return track = tracks.Length == 1 ? tracks[0] : null;
        }

        public LibraryFile? Resolve(string name)
        {
            if (!cache.TryGetValue(name, out var file))
                cache[name] = file = name == firstAudio || name == firstImage ?
                    new(Path.Combine(directory, name)) : LibraryPaths.LocalAsset(directory, name);
            return file;
        }
    }
}
