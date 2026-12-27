using System.Text.Json;

namespace YokkoNeko.Library.Selection;

// Shared by successive catalog snapshots. Only unmodified charts go to disk.
// Bump the file revision if note import, Rebirth or the Neko formula changes.
public sealed class StarCache(string directory)
{
    private const int Limit = 125_000;
    // V1 has no scroll information. Never interpret an old missing flag as constant speed.
    private readonly string path = Path.Combine(directory, "stars-v2.jsonl");
    private readonly Dictionary<string, SongRating> entries = new(StringComparer.Ordinal);
    private bool loaded;
    private bool writable = true;
    internal readonly SemaphoreSlim Worker = new(1);
    private sealed record Entry(string Key, SongRating Value);

    // Called on the rating worker, never from card rendering.
    internal SongRating? Find(string key, CancellationToken token)
    {
        if (!loaded)
        {
            try
            {
                if (File.Exists(path))
                {
                    if (new FileInfo(path).Length > 48 * 1024 * 1024)
                    {
                        writable = false;
                        loaded = true;
                        return null;
                    }
                    foreach (string line in File.ReadLines(path))
                    {
                        token.ThrowIfCancellationRequested();
                        if (entries.Count >= Limit) break;
                        if (line.Length is 0 or > 1024) continue;
                        try
                        {
                            if (JsonSerializer.Deserialize<Entry>(line) is { Key.Length: > 0, Value.EndMs: >= 0,
                                Value.Difficulty.Stars: >= 0 and < double.PositiveInfinity } row &&
                                Enum.IsDefined(row.Value.Difficulty.Algorithm)) entries[row.Key] = row.Value;
                        }
                        catch (JsonException) { /* Ignore interrupted writes. */ }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { writable = false; }
            loaded = true;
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
