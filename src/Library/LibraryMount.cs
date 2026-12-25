namespace YokkoNeko.Library;

// One mount per external root. Files remain owned by the source application.
public sealed class LibraryMount : IDisposable
{
    private readonly object gate = new();
    private CancellationTokenSource? active;
    private ScanResult? snapshot;
    private LibraryWatcher? watcher;
    private bool disposed;
    private readonly bool autoSync;

    public string Root { get; }
    public ScanResult Snapshot => Volatile.Read(ref snapshot) ?? throw new ObjectDisposedException(nameof(LibraryMount));
    public bool Watching => Volatile.Read(ref watcher) is { Lost: false };
    public string? WatchError { get; private set; }
    // Raised on the worker thread. Incomplete attempts have diagnostics but do not replace Snapshot.
    public event Action<ScanResult>? Refreshed;

    private LibraryMount(string root, bool autoSync)
    {
        Root = root;
        this.autoSync = autoSync;
    }

    public static Task<LibraryMount> MountAsync(string path, IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default, bool autoSync = true, ScanResult? seed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var mount = new LibraryMount(Path.GetFullPath(path), autoSync);
        return Task.Run(() =>
        {
            try
            {
                // Queue changes before scanning so imports during initial indexing aren't lost.
                if (autoSync) mount.ConfigureWatcher(null);
                var initial = ChartScanner.Run(mount.Root, seed, progress, cancellationToken);
                mount.snapshot = initial;
                if (mount.watcher is { } listener) _ = listener.ListenAsync(mount);
                return mount;
            }
            catch
            {
                mount.Dispose();
                throw;
            }
        }, cancellationToken);
    }

    private void ConfigureWatcher(string? resolved)
    {
        try
        {
            var next = new LibraryWatcher(Root, resolved ?? LibraryPaths.ResolveRoot(Root));
            watcher?.Dispose();
            watcher = next;
            WatchError = null;
        }
        catch (Exception e) when (ScanBuilder.FileError(e))
        {
            WatchError = e.Message;
        }
    }

    public Task<ScanResult> RefreshAsync(IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default) => RefreshCore(progress, cancellationToken, null, false);

    internal Task<ScanResult> SynchronizeAsync(HashSet<string>? paths, CancellationToken token)
        => RefreshCore(null, token, paths, true);

    private async Task<ScanResult> RefreshCore(IProgress<ScanProgress>? progress, CancellationToken cancellationToken,
        HashSet<string>? paths, bool automatic)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var next = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ScanResult previous;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (automatic && active != null) throw new OperationCanceledException();
            active?.Cancel();
            active = next;
            previous = Snapshot;
        }

        try
        {
            // Re-resolve storage.ini after a lazer library move. While the database
            // is offline, never replace the last snapshot with a walk of blob files.
            var result = await Task.Run(() => ChartScanner.Run(Root, previous, progress, next.Token,
                paths, requireLazer: previous.LazerDatabase != null), next.Token).ConfigureAwait(false);
            lock (gate)
            {
                next.Token.ThrowIfCancellationRequested();
                if (result.IsComplete)
                {
                    Volatile.Write(ref snapshot, result);
                    if (autoSync && (watcher == null || watcher.Lost || watcher.Resolved != result.ResolvedPath))
                    {
                        var old = watcher;
                        ConfigureWatcher(result.ResolvedPath);
                        if (watcher != old && watcher != null) _ = watcher.ListenAsync(this);
                    }
                }
            }
            Refreshed?.Invoke(result);
            return result;
        }
        finally
        {
            lock (gate)
                if (active == next) active = null;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            active?.Cancel();
            watcher?.Dispose();
            watcher = null;
            Refreshed = null;
            Volatile.Write(ref snapshot, null);
        }
    }
}
