using System.Text;
using System.Text.Json;

namespace YokkoNeko.Library.Selection;

// Shared by successive catalog snapshots. Only unmodified charts go to disk.
// Bump the file revision if note import or a rating formula changes.
public sealed class StarCache(string directory, bool persistMinaPatterns = false)
{
    private const int Limit = 125_000;
    // V1 has no scroll information. Never interpret an old missing flag as constant speed.
    private readonly string path = Path.Combine(directory, "stars-v2.jsonl");
    private Dictionary<string, SongRating> entries = new(StringComparer.Ordinal);
    private StarCacheReader? reader = new();
    internal bool KnownEmpty => empty;
    private volatile bool empty;
    private bool writable = true;
    private readonly SemaphoreSlim access = new(1, 1);
    private readonly StringBuilder pending = new();
    private int buffered;
    internal RatingBatch Batch { get; } = new();
    internal PatternArchive? Patterns { get; } = persistMinaPatterns ? new(directory) : null;
    public void Navigated() => Batch.Defer();
    // The stricter filter can only remove labels. Reuse old negative rows
    // without reloading their charts or recalculating their difficulty.
    internal const int SvRevision = 3;
    internal readonly record struct Entry(string Key, SongRating Value, int SvRevision);

    // The picker has expired. Let an in-flight write finish without blocking
    // the UI, then drop both the ratings and the dictionary's backing arrays.
    public async Task ReleaseAsync()
    {
        await access.WaitAsync().ConfigureAwait(false);
        try
        {
            if (buffered != 0) await Task.Run(FlushLocked).ConfigureAwait(false);
            entries = new(StringComparer.Ordinal);
            reader = new();
            empty = false;
        }
        finally { access.Release(); }
    }

    // Called on the rating worker, never from card rendering.
    internal SongRating? Find(string key, CancellationToken token)
    {
        access.Wait(token);
        try
        {
            if (reader != null)
            {
                try { writable = reader.Read(path, entries, Limit, token); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { writable = false; }
                reader = null;
                empty = entries.Count == 0;
            }
            return entries.GetValueOrDefault(key);
        }
        finally { access.Release(); }
    }

    internal void Store(string key, SongRating rating, bool batch)
    {
        access.Wait();
        try
        {
            // A released snapshot must not repopulate the next reader.
            if (reader != null || entries.Count >= Limit || !entries.TryAdd(key, rating)) return;
            empty = false;
            if (!writable) return;
            pending.Append('\n').Append(JsonSerializer.Serialize(new Entry(key, rating, SvRevision)));
            if (++buffered >= 32 || !batch) FlushLocked();
        }
        finally { access.Release(); }
    }

    internal void Flush()
    {
        access.Wait();
        try { FlushLocked(); }
        finally { access.Release(); }
    }

    private void FlushLocked()
    {
        if (buffered == 0) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, pending.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { writable = false; }
        pending.Clear();
        buffered = 0;
    }
}
