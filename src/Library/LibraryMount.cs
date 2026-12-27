using YokkoNeko.Library.Index;

namespace YokkoNeko.Library;

// One mount per external root. Files remain owned by the source application.
public sealed class LibraryMount : IDisposable
{
    private readonly object gate = new();
    private CancellationTokenSource? active;
    private CancellationTokenSource? reconnect;
    private ScanResult? snapshot;
    private LibraryWatcher? watcher;
    private bool disposed;
    private readonly bool autoSync;
    private readonly bool cachedLazer;

    public string Root { get; }
    public ScanResult Snapshot => Volatile.Read(ref snapshot) ?? throw new ObjectDisposedException(nameof(LibraryMount));
    public bool Watching => Volatile.Read(ref watcher) is { Lost: false };
    public string? WatchError { get; private set; }
    // Raised on the worker thread. Incomplete attempts have diagnostics but do not replace Snapshot.
    public event Action<ScanResult>? Refreshed;

    private LibraryMount(string root, bool autoSync, bool cachedLazer)
    {
        Root = root;
        this.autoSync = autoSync;
        this.cachedLazer = cachedLazer;
    }

    public static Task<LibraryMount> MountAsync(string path, IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default, bool autoSync = true, ScanResult? seed = null, bool rebuild = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var mount = new LibraryMount(Path.GetFullPath(path), autoSync, seed?.LazerDatabase != null);
        return Task.Run(() =>
        {
            try
            {
                // Queue changes before scanning so imports during initial indexing aren't lost.
                if (autoSync) mount.ConfigureWatcher(null);
                var initial = ChartScanner.Run(mount.Root, rebuild ? null : seed, progress, cancellationToken,
                    requireLazer: seed?.LazerDatabase != null, readFiles: rebuild);
                // Keep the verified scanner state (including the live stable database),
                // but share the rows already being displayed instead of retaining two libraries.
                if (seed != null && IndexSnapshot.Same(seed, initial, cancellationToken))
                    initial = initial with { Charts = seed.Charts, Sets = seed.Sets, Collections = seed.Collections };
                mount.snapshot = initial;
                if (autoSync) mount.StartListening();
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
        reconnect?.Cancel();
        reconnect = null;
        watcher?.Dispose();
        watcher = null;
        try
        {
            watcher = new LibraryWatcher(Root, resolved ?? LibraryPaths.ResolveRoot(Root));
            WatchError = null;
        }
        catch (Exception e) when (ScanBuilder.FileError(e))
        {
            WatchError = Runtime.FailureReason.Describe(e);
        }
    }

    private void StartListening()
    {
        if (watcher != null) _ = watcher.ListenAsync(this);
        else _ = ResumeAsync(reconnect = new CancellationTokenSource());
    }

    private async Task ResumeAsync(CancellationTokenSource request)
    {
        using (request)
        {
            LibraryWatcher next;
            try { next = await LibraryWatcher.ReconnectAsync(Root, request.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
            lock (gate)
            {
                if (request.IsCancellationRequested) { next.Dispose(); return; }
                reconnect = null;
                watcher = next;
                WatchError = null;
                _ = next.ListenAsync(this, reconcile: true);
            }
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
            // Realm also changes for scores, settings and skins. Suppress redisplay when
            // the client wrote unrelated records. Local art/audio edits still invalidate views.
            bool metadataOnly = previous.LazerDatabase != null || paths is { Count: > 0 } &&
                paths.All(path => LibraryPaths.IsStableFile(path));
            var result = await Task.Run(() => ChartScanner.Run(Root, previous, progress, next.Token,
                paths, requireLazer: cachedLazer || previous.LazerDatabase != null), next.Token).ConfigureAwait(false);
            if (automatic && metadataOnly && previous.IsComplete && IndexSnapshot.Same(previous, result, next.Token))
                result = result with { Charts = previous.Charts, Sets = previous.Sets, Collections = previous.Collections };
            lock (gate)
            {
                next.Token.ThrowIfCancellationRequested();
                if (result.IsComplete)
                {
                    Volatile.Write(ref snapshot, result);
                    if (autoSync && (watcher == null || watcher.Lost || watcher.Resolved != result.ResolvedPath))
                    {
                        ConfigureWatcher(result.ResolvedPath);
                        StartListening();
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
            reconnect?.Cancel();
            reconnect = null;
            watcher?.Dispose();
            watcher = null;
            Refreshed = null;
            Volatile.Write(ref snapshot, null);
        }
    }
}
