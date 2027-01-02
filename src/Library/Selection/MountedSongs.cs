using YokkoNeko.Library.Index;

namespace YokkoNeko.Library.Selection;

public sealed record SongSnapshot(SongIndex Songs, string? Warning, int Reused, int Focus);
public enum LibraryOpenMode { Verify, Browse, Rebuild }

// Watches publish only a revision. The UI accepts a complete replacement between rounds,
// never while chart IDs are in use by a play session or asynchronous selection operation.
public sealed class MountedSongs : IDisposable
{
    private readonly string directory;
    private readonly List<MountedSource> mounts = [];
    private readonly CancellationTokenSource lifetime = new();
    private sealed record Prepared(int Revision, bool Partial, SongIndex Index, string? Warning, int Reused);
    private Task<Prepared>? pending;
    private SongIndex? displayed;
    private bool restorePending;
    private SourceOpening? verification;
    private LibraryProgress? openingProgress;
    private int revision;
    private int applied;
    // Worker notification only. The owner still decides when it is safe to replace chart IDs.
    public event Action<MountedSongs>? UpdateAvailable;
    public bool Changed => Volatile.Read(ref revision) != Volatile.Read(ref applied);
    public Task Validation { get; private set; } = Task.CompletedTask;
    public void Navigated()
    {
        if (!Validation.IsCompleted) verification?.Navigated();
    }
    public bool ShowingBatch { get; private set; }
    public bool Watching(string path) => mounts.Any(source => source.Watching(path));
    internal ScanResult? Snapshot(string path, CancellationToken token)
    {
        string? warning = null;
        return mounts.Find(m => LibrarySources.Paths.Equals(m.Root, path))?.Read(null, ref warning, token);
    }
    public LibrarySources Sources { get; private set; }
    private MountedSongs(string directory, LibrarySources sources) => (this.directory, Sources) = (directory, sources);

    public static async Task<MountedSongs> OpenAsync(string directory, LibrarySources sources, string demos,
        CancellationToken token = default, LibraryOpenMode mode = LibraryOpenMode.Verify, LibraryProgress? progress = null,
        CachedSelection? cached = null)
    {
        var library = new MountedSongs(directory, sources);
        try
        {
            if (mode == LibraryOpenMode.Browse && cached != null &&
                await cached.RestoreAsync(sources, token).ConfigureAwait(false) is { } index)
            {
                foreach (var (root, scan) in cached.Entries)
                    library.mounts.Add(new MountedSource(root, scan, library.Refreshed));
                library.openingProgress = progress;
                library.restorePending = true;
                library.pending = Task.FromResult(new Prepared(0, false, index, null, index.Charts.Length));
                return library;
            }
            var roots = sources.Active switch
            {
                LibrarySources.BuiltIn => new[] { demos },
                LibrarySources.All => sources.Roots,
                _ => new[] { sources.Active }
            };
            if (mode == LibraryOpenMode.Browse && roots.Length > 1)
            {
                foreach (string root in roots)
                {
                    token.ThrowIfCancellationRequested();
                    var seed = SongIndexCache.Read(directory, root, token);
                    library.mounts.Add(new MountedSource(root, seed, library.Refreshed));
                }
                library.openingProgress = progress;
                library.restorePending = library.mounts.Any(source => source.HasIndex);
                if (!library.restorePending)
                    await library.StartOpeningAsync(progress, token).ConfigureAwait(false);
                return library;
            }
            foreach (string root in roots)
                await library.AttachAsync(root, sources.Active != LibrarySources.BuiltIn, roots.Length == 1,
                    mode, progress, token).ConfigureAwait(false);
            return library;
        }
        catch { library.Dispose(); throw; }
    }

    private async Task<MountedSource> AttachAsync(string root, bool external, bool single, LibraryOpenMode mode,
        LibraryProgress? progress, CancellationToken token, bool requireIndex = false)
    {
        token.ThrowIfCancellationRequested();
        var seed = external ? SongIndexCache.Read(directory, root, token) : null;
        var source = new MountedSource(root, seed, Refreshed);
        mounts.Add(source);
        // A newly imported difference needs its previously mounted base in the same
        // snapshot. Let cached sources validate in the background as usual.
        if (requireIndex && !source.HasIndex) mode = LibraryOpenMode.Verify;
        if (mode == LibraryOpenMode.Browse && (!single || source.HasIndex))
        {
            openingProgress = progress;
            restorePending = true;
        }
        else if (mode == LibraryOpenMode.Browse && single && external)
            await StartOpeningAsync(progress, token).ConfigureAwait(false);
        else
        {
            await source.ConnectAsync(external, false, token, progress, rebuild: mode == LibraryOpenMode.Rebuild)
                .ConfigureAwait(false);
            progress?.FinishSource();
        }
        return source;
    }

    // Stage the whole drop before replacing the active view. Reuse successful mounts so
    // validation never requires a second scan and failed paths do not consume source slots.
    public static async Task<(MountedSongs? Library, int Accepted, bool Full, string? Warning)> OpenDropAsync(
        string directory, LibrarySources saved, string[] paths, bool combine, LibraryProgress progress,
        CancellationToken token, bool courseImport = false)
    {
        var library = new MountedSongs(directory, saved);
        try
        {
            var accepted = new HashSet<string>(LibrarySources.Paths);
            bool single = paths.Length == 1 && !combine && !courseImport;
            bool full = false;
            string? focus = null, warning = null;
            foreach (string path in paths)
            {
                token.ThrowIfCancellationRequested();
                if (!Path.IsPathFullyQualified(path)) continue;
                var primary = Directory.Exists(path) ? path : ArchiveVolumes.Primary(path);
                if (!LibrarySources.Paths.Equals(primary, path) && !File.Exists(primary))
                {
                    warning ??= Core.Issue.With("issue.file", Path.GetFileName(primary), "issue.archive.volume");
                    continue;
                }
                if (courseImport && !IsCourseSource(primary)) continue;
                var candidate = library.Sources.TrySelectPath(primary, combine || accepted.Count > 0, out var root);
                if (accepted.Contains(root)) continue;
                if (candidate == null)
                {
                    full = true;
                    continue;
                }
                bool libraryRoot = Directory.Exists(root) || LibraryPaths.IsLibraryFile(root);
                var mode = single && libraryRoot ? LibraryOpenMode.Browse : LibraryOpenMode.Verify;
                var source = await library.AttachAsync(root, true, single, mode, progress, token).ConfigureAwait(false);
                var scan = source.Read(null, ref warning, token);
                if (scan.Charts.FirstOrDefault(PlayFiles.Supported) is not { } first)
                {
                    library.mounts.Remove(source);
                    source.Dispose();
                    continue;
                }
                accepted.Add(root);
                focus ??= SongHistory.Identity(first);
                library.Sources = libraryRoot ? candidate with { Focus = focus } : candidate.WithImportedChart(focus);
            }
            if (accepted.Count == 0)
            {
                library.Dispose();
                return (null, 0, full, warning);
            }
            if (library.Sources.Active == LibrarySources.All)
                foreach (string root in saved.Roots)
                    if (!accepted.Contains(root))
                        await library.AttachAsync(root, true, false, LibraryOpenMode.Browse, progress, token,
                            requireIndex: courseImport)
                            .ConfigureAwait(false);
            return (library, accepted.Count, full, warning);
        }
        catch { library.Dispose(); throw; }
    }

    private static bool IsCourseSource(string path)
    {
        if (!Path.IsPathFullyQualified(path)) return false;
        if (Directory.Exists(path)) return true;
        var extension = Path.GetExtension(path.AsSpan());
        return File.Exists(path) && (ChartArchive.IsPackage(extension) || ArchiveVolumes.IsNumbered(path) ||
            Import.ChartReader.IsPlayableFormat(extension));
    }

    private void Refreshed()
    {
        Interlocked.Increment(ref revision);
        UpdateAvailable?.Invoke(this);
    }

    private async Task StartOpeningAsync(LibraryProgress? progress, CancellationToken token)
    {
        var opening = new SourceOpening(mounts.ToArray(), progress);
        Validation = opening.RunAsync(lifetime.Token);
        await Task.WhenAny(Validation, opening.Ready).WaitAsync(token).ConfigureAwait(false);
    }

    // Called by the idle menu poll. Keep the current list usable during the disk
    // write and new search-index build. Coalesce changes that arrive mid-build.
    public bool PrepareUpdate()
    {
        if (!Changed || pending is { IsCompleted: false }) return false;
        if (pending != null && (!pending.IsCompletedSuccessfully ||
            pending.Result.Revision == Volatile.Read(ref revision))) return true;
        var stop = lifetime.Token;
        pending = Task.Run(() => Build(stop), stop);
        if (UpdateAvailable != null)
            _ = pending.ContinueWith(_ => UpdateAvailable?.Invoke(this), stop,
                TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        return false;
    }

    private Prepared Build(CancellationToken token)
    {
        var version = Volatile.Read(ref revision);
        token.ThrowIfCancellationRequested();
        var scans = new ScanResult[mounts.Count];
        string? warning = null;
        string? local = Sources.Active == LibrarySources.BuiltIn ? null : directory;
        for (int i = 0; i < scans.Length; i++)
            scans[i] = mounts[i].Read(local, ref warning, token);
        // Keep the bundled files byte-identical for score and replay matching.
        if (Sources.Active == LibrarySources.BuiltIn && scans.Length == 1)
            scans[0] = scans[0] with
            {
                Sets = scans[0].Sets.Select(set => set with
                {
                    Difficulties = set.Difficulties.Select(chart => chart.Metadata.Creator == "YOKKO Neko"
                        ? chart with { Metadata = chart.Metadata with { Creator = "YOKKO" } }
                        : chart).ToArray()
                }).ToArray()
            };
        bool partial = scans.Any(s => s.IsOpening);
        var index = scans.Length == 1 ? new SongIndex(scans[0], token,
            Sources.Active == LibrarySources.BuiltIn ? "YOKKO Originals" : "", displayed)
            : SongIndex.Combine(scans, token, displayed);
        return new(version, partial, index, warning, scans.Sum(s => s.Progress.Reused));
    }

    public SongSnapshot Read(string? focus, CancellationToken token = default, TimeSpan validationDelay = default)
    {
        token.ThrowIfCancellationRequested();
        var work = Interlocked.Exchange(ref pending, null);
        var view = work == null ? Build(token) : work.GetAwaiter().GetResult();
        // The user may have selected a different difficulty while the replacement was built.
        int selected = SongHistory.Find(view.Index.Charts, focus, token);
        ShowingBatch = view.Partial;
        displayed = view.Index;
        Volatile.Write(ref applied, view.Revision);
        if (restorePending)
        {
            restorePending = false;
            verification = new SourceOpening(mounts.ToArray(), openingProgress);
            Validation = verification.RunAsync(lifetime.Token, validationDelay);
        }
        return new(view.Index, view.Warning, view.Reused, selected);
    }

    public void Dispose()
    {
        if (lifetime.IsCancellationRequested) return;
        UpdateAvailable = null;
        displayed = null;
        lifetime.Cancel();
        foreach (var mount in mounts) mount.Dispose();
        lifetime.Dispose();
    }
}
