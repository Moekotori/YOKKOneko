namespace YokkoNeko.Library.Selection;

public sealed record SongSnapshot(SongIndex Songs, string? Warning, int Reused, int Focus);

// Watches publish only a revision. The UI accepts a complete replacement between rounds,
// never while chart IDs are in use by a play session or asynchronous selection operation.
public sealed class MountedSongs : IDisposable
{
    private readonly string directory;
    private readonly List<LibraryMount> mounts = [];
    private int revision;
    private int applied;
    public bool Changed => Volatile.Read(ref revision) != Volatile.Read(ref applied);
    public LibrarySources Sources { get; }
    private MountedSongs(string directory, LibrarySources sources) => (this.directory, Sources) = (directory, sources);

    public static async Task<MountedSongs> OpenAsync(string directory, LibrarySources sources, string demos,
        CancellationToken token = default)
    {
        var library = new MountedSongs(directory, sources);
        try
        {
            var roots = sources.Active switch
            {
                LibrarySources.BuiltIn => new[] { demos },
                LibrarySources.All => sources.Roots,
                _ => new[] { sources.Active }
            };
            foreach (string root in roots)
            {
                token.ThrowIfCancellationRequested();
                var seed = sources.Active == LibrarySources.BuiltIn ? null : SongIndexCache.Read(directory, root, token);
                var mount = await LibraryMount.MountAsync(root, cancellationToken: token,
                    autoSync: sources.Active != LibrarySources.BuiltIn, seed: seed).ConfigureAwait(false);
                library.mounts.Add(mount);
                mount.Refreshed += library.Refreshed;
            }
            return library;
        }
        catch { library.Dispose(); throw; }
    }

    private void Refreshed(ScanResult result) => Interlocked.Increment(ref revision);

    public SongSnapshot Read(string? focus, CancellationToken token = default)
    {
        var version = Volatile.Read(ref revision);
        var scans = mounts.Select(m => m.Snapshot).ToArray();
        string? warning = null;
        for (int i = 0; i < scans.Length; i++)
        {
            var scan = scans[i];
            warning ??= scan.Issues.FirstOrDefault()?.Reason ?? mounts[i].WatchError;
            if (Sources.Active != LibrarySources.BuiltIn) SongIndexCache.Save(directory, mounts[i].Root, scan, token);
        }
        var index = scans.Length == 1 ? new SongIndex(scans[0], token,
            Sources.Active == LibrarySources.BuiltIn ? "YOKKO Originals" : "") : SongIndex.Combine(scans, token);
        int selected = -1;
        if (focus != null)
            selected = Array.FindIndex(index.Charts, c => SongHistory.Identity(c) == focus);
        Volatile.Write(ref applied, version);
        return new(index, warning, scans.Sum(s => s.Progress.Reused), selected);
    }

    public void Dispose()
    {
        foreach (var mount in mounts)
        {
            mount.Refreshed -= Refreshed;
            mount.Dispose();
        }
    }
}
