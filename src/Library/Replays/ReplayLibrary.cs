namespace YokkoNeko.Library.Replays;

public readonly record struct ReplayProgress(int Done, int Total, ReplayImport? Available = null);
public sealed record ReplayImport(ReplayShelf Shelf, int Added, int Duplicates, int Skipped,
    bool Truncated, string[] Errors, ReplayRow? Single);

// One serialized writer per selection session. Cancellation leaves completed
// copies intact and a later refresh binds them against the new chart snapshot.
public sealed class ReplayLibrary(string profile)
{
    private readonly SemaphoreSlim writer = new(1);
    private ReplayArchive? archive;

    public async Task<ReplayImport> RefreshAsync(IndexedChart[] charts, string[] libraries,
        string[] paths, bool discover, bool windowsDefaults, IProgress<ReplayProgress>? progress,
        CancellationToken token, string[]? folders = null)
    {
        await writer.WaitAsync(token).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => Refresh(charts, libraries, paths, discover, windowsDefaults,
                progress, token, folders), token).ConfigureAwait(false);
        }
        finally { writer.Release(); }
    }

    private ReplayImport Refresh(IndexedChart[] charts, string[] libraries, string[] paths,
        bool discover, bool windowsDefaults, IProgress<ReplayProgress>? progress, CancellationToken token,
        string[]? folders)
    {
        archive?.Recheck(token);
        var store = archive ??= new ReplayArchive(profile, token);
        bool manual = paths.Length > 0;
        int added = 0, duplicate = 0, skipped = 0;
        List<string> errors = [];
        string? single = null;
        bool truncated = false;

        if (Directory.Exists(store.LocalDirectory))
            Load(ReplayLocations.Select([store.LocalDirectory], token), true);
        // A cold import can include thousands of stable scores. Return saved
        // rows first, before probing any client or decompressing a new file.
        if (discover && !manual && store.Count > 0 && progress != null)
            progress.Report(new(0, 0, Publish(false)));
        if (manual) Load(ReplayLocations.Select(paths, token), false);
        else if (discover) Load(ReplayLocations.Discover(libraries, windowsDefaults, token, folders), false);
        return Publish(true);

        ReplayImport Publish(bool complete)
        {
            store.Save(token);
            var shelf = new ReplayShelf(store, charts, token);
            return new(shelf, added, duplicate, skipped, truncated, [.. errors],
                complete && single != null ? shelf.Find(single) : null);
        }

        void Load(ReplayLocations batch, bool local)
        {
            if (!local)
            {
                skipped += batch.Unavailable;
                truncated |= batch.Truncated;
                errors.AddRange(batch.Errors.Take(5 - errors.Count));
            }
            int done = 0, nextPage = 32;
            foreach (var candidate in batch.Files)
            {
                token.ThrowIfCancellationRequested();
                if (!local && done % 32 == 0) progress?.Report(new(done, batch.Files.Count));
                done++;
                try
                {
                    var (entry, fresh) = store.Import(candidate, token, automatic: local || !manual);
                    if (local) continue;
                    if (fresh) added++;
                    else duplicate++;
                    if (manual && paths.Length == 1 && batch.Files.Count == 1 &&
                        string.Equals(candidate.Path, Path.GetFullPath(paths[0]), StringComparison.OrdinalIgnoreCase))
                        single = store.Location(entry);
                }
                catch (Exception ex) when (ScanBuilder.FileError(ex))
                {
                    if (!local) skipped++;
                    if (errors.Count < 5)
                    {
                        string message = Runtime.FailureReason.Describe(ex);
                        errors.Add(Core.Issue.With("issue.file", candidate.Name, message));
                    }
                }
                // Commit and publish on growing intervals, never per item. The
                // immutable page outlives cancellation when the player starts a replay.
                if (!local && progress != null && added >= nextPage && done < batch.Files.Count)
                {
                    progress.Report(new(done, batch.Files.Count, Publish(false)));
                    nextPage += Math.Min(nextPage, 4096);
                }
            }
        }
    }
}
