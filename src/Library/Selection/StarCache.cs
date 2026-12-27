using System.Text.Json;

namespace YokkoNeko.Library.Selection;

// Shared by successive catalog snapshots. Only unmodified charts go to disk.
// Bump the file revision if note import or a rating formula changes.
public sealed class StarCache(string directory)
{
    private const int Limit = 125_000;
    // V1 has no scroll information. Never interpret an old missing flag as constant speed.
    private readonly string path = Path.Combine(directory, "stars-v2.jsonl");
    private Dictionary<string, SongRating> entries = new(StringComparer.Ordinal);
    private StarCacheReader? reader = new();
    private bool writable = true;
    internal readonly SemaphoreSlim Worker = new(1);
    internal readonly record struct Entry(string Key, SongRating Value);

    // The picker has expired. Let an in-flight write finish without blocking
    // the UI, then drop both the ratings and the dictionary's backing arrays.
    public async Task ReleaseAsync()
    {
        await Worker.WaitAsync().ConfigureAwait(false);
        try
        {
            entries = new(StringComparer.Ordinal);
            reader = new();
        }
        finally { Worker.Release(); }
    }

    // Called on the rating worker, never from card rendering.
    internal SongRating? Find(string key, CancellationToken token)
    {
        if (reader != null)
        {
            try { writable = reader.Read(path, entries, Limit, token); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { writable = false; }
            reader = null;
        }
        return entries.GetValueOrDefault(key);
    }

    internal void Store(string key, SongRating rating)
    {
        if (entries.Count >= Limit || !entries.TryAdd(key, rating) || !writable) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, "\n" + JsonSerializer.Serialize(new Entry(key, rating)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { writable = false; }
    }
}
