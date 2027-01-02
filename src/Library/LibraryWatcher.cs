using System.Threading.Channels;

namespace YokkoNeko.Library;

// File notifications are hints. Coalesce bursts, bound the queue, and reconcile
// the full source after overflow or a lost directory handle.
internal sealed class LibraryWatcher : IDisposable
{
    private readonly List<FileSystemWatcher> watchers = [];
    private readonly CancellationTokenSource stop = new();
    private readonly Channel<string> pending = Channel.CreateBounded<string>(1024);
    private readonly string? database;
    private readonly Timer? timer;
    private volatile byte[]? header;
    private int overflow;
    private long lastWrite;
    private int lost;
    public string Resolved { get; }

    public LibraryWatcher(string path, string resolved)
    {
        string selected = Path.TrimEndingDirectorySeparator(path);
        Resolved = resolved;
        try
        {
            // Watching a missing directory as a single file in its parent would
            // miss every nested import when the drive comes back.
            if (!Path.Exists(resolved)) throw new DirectoryNotFoundException(resolved);
            if (LibraryPaths.IsLazerDatabase(resolved))
            {
                database = resolved;
                string parent = Path.GetDirectoryName(resolved)!;
                if (Path.GetFileName(selected).Equals("storage.ini", StringComparison.OrdinalIgnoreCase))
                    Watch(Path.GetDirectoryName(selected)!, "storage.ini", false);
                else if (Directory.Exists(selected) && !Path.GetFileName(selected).Equals("files", StringComparison.OrdinalIgnoreCase))
                    Watch(selected, "storage.ini", false);
                Watch(parent, Path.GetFileName(resolved), false);
                Watch(Path.Combine(parent, "files"), "*", true);
                header = ReadHeader();
                // Memory-mapped Realm commits can bypass file modification notifications.
                timer = new Timer(CheckDatabase, null, 500, 500);
            }
            else if (Directory.Exists(resolved))
            {
                Watch(resolved, "*", true);
                string owner = LibraryPaths.CollectionOwner(selected, resolved);
                if (owner != resolved)
                {
                    Watch(owner, "collection.db", false);
                    Watch(owner, "osu!.db", false);
                    string covers = Path.Combine(owner, "Data", "bt");
                    if (Directory.Exists(covers)) Watch(covers, "*.jpg", false);
                }
                if (selected != resolved) Watch(owner, "osu!.*.cfg", false);
            }
            else if (resolved.EndsWith(".osb", StringComparison.OrdinalIgnoreCase))
                Watch(Path.GetDirectoryName(resolved)!, "*", false);
            else Watch(Path.GetDirectoryName(resolved)!, ArchiveVolumes.WatchFilter(resolved), false);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Watch(string folder, string filter, bool recursive)
    {
        var watcher = new FileSystemWatcher(folder, filter)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
            IncludeSubdirectories = recursive,
            InternalBufferSize = 32768
        };
        watchers.Add(watcher);
        watcher.Changed += Changed;
        watcher.Created += Changed;
        watcher.Deleted += Changed;
        watcher.Renamed += (_, e) => { Enqueue(e.OldFullPath); Enqueue(e.FullPath); };
        watcher.Error += (_, _) => { Interlocked.Exchange(ref lost, 1); Enqueue(""); };
        watcher.EnableRaisingEvents = true;
    }

    private byte[]? ReadHeader()
    {
        try
        {
            using var file = File.OpenHandle(database!, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            Span<byte> bytes = stackalloc byte[32];
            if (RandomAccess.Read(file, bytes, 0) != bytes.Length) return null;
            var previous = header;
            return bytes.SequenceEqual(previous) ? previous : bytes.ToArray();
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { return null; }
    }

    private void CheckDatabase(object? state)
    {
        var next = ReadHeader();
        if (next.AsSpan().SequenceEqual(header)) return;
        header = next;
        Enqueue(database!);
    }

    private void Changed(object sender, FileSystemEventArgs e)
    {
        // Windows also emits delayed directory timestamp updates. File events
        // and directory create/delete/rename already describe the actual change.
        if (e.ChangeType == WatcherChangeTypes.Changed && Directory.Exists(e.FullPath)) return;
        Enqueue(e.FullPath);
    }

    private void Enqueue(string path)
    {
        Volatile.Write(ref lastWrite, Environment.TickCount64);
        if (!pending.Writer.TryWrite(path)) Interlocked.Exchange(ref overflow, 1);
    }

    // Small folder drops settle quickly. A client unpacking a large batch still
    // gets the old coalescing window, bounded even under continuous writes.
    private async Task WaitForBatch(CancellationToken token)
    {
        if (database != null)
        {
            await Task.Delay(150, token).ConfigureAwait(false);
            return;
        }
        long limit = Environment.TickCount64 + 150;
        while (true)
        {
            long wait = Math.Min(limit, Volatile.Read(ref lastWrite) + 40) - Environment.TickCount64;
            if (wait <= 0) return;
            await Task.Delay((int)wait, token).ConfigureAwait(false);
        }
    }

    public bool Lost => Volatile.Read(ref lost) != 0;

    // Retry attachment without repeatedly walking a large, unwatchable source.
    public static async Task<LibraryWatcher> ReconnectAsync(string root, CancellationToken token)
    {
        for (int delay = 500; ; delay = Math.Min(delay * 2, 30000))
        {
            await Task.Delay(delay, token).ConfigureAwait(false);
            if (!Path.Exists(root)) continue;
            try { return new LibraryWatcher(root, LibraryPaths.ResolveRoot(root)); }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
    }

    public async Task ListenAsync(LibraryMount mount, bool reconcile = false)
    {
        var token = stop.Token;
        int retryMs = 500;
        try
        {
            // A client may be replacing its database at the first open. Reconcile
            // once the writer releases it even if the OS posts no further event.
            if (reconcile || !mount.Snapshot.IsComplete) Enqueue("");
            while (await pending.Reader.WaitToReadAsync(token).ConfigureAwait(false))
            {
                await WaitForBatch(token).ConfigureAwait(false);
                var changes = new HashSet<string>(OperatingSystem.IsWindows()
                    ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
                while (changes.Count < 1024 && pending.Reader.TryRead(out var path))
                    changes.Add(path);
                bool full = Interlocked.Exchange(ref overflow, 0) != 0 || changes.Contains("") || Lost;
                try
                {
                    if (database != null) header = ReadHeader();
                    var result = await mount.SynchronizeAsync(full ? null : changes, token).ConfigureAwait(false);
                    if (result.IsComplete)
                    {
                        retryMs = 500;
                        continue;
                    }
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
                await Task.Delay(retryMs, token).ConfigureAwait(false);
                retryMs = Math.Min(30000, retryMs * 2);
                Enqueue("");
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (token.IsCancellationRequested) { }
    }

    public void Dispose()
    {
        stop.Cancel();
        timer?.Dispose();
        foreach (var watcher in watchers) watcher.Dispose();
        pending.Writer.TryComplete();
        stop.Dispose();
    }
}
