using System.Text.Json;

namespace YokkoNeko.Library.Selection;

// A failed read never authorises an empty snapshot to replace the player's file.
internal sealed class ShelfStore(string directory)
{
    private readonly string path = Path.Combine(directory, "shelves.json");
    private string? revision;
    private bool recovering;
    private volatile bool writable;
    public bool Writable => writable;
    public string? Notice { get; private set; }

    private static string? Read(string file)
    {
        try { return File.ReadAllText(file); }
        catch (FileNotFoundException) { return null; }
    }

    private static SongShelves? Parse(string? text)
    {
        if (text == null) return null;
        try
        {
            var saved = JsonSerializer.Deserialize<SongShelves>(text);
            if (saved is not { Favourites: not null, Recent: not null, Collections: not null } ||
                saved.Collections.Values.Any(group => group == null)) return null;
            var empty = new SongShelves([], []);
            return saved with
            {
                Osu = saved.Osu?.WithComparers(StringComparer.OrdinalIgnoreCase) ?? empty.Osu,
                RaceReplays = saved.RaceReplays ?? empty.RaceReplays,
                RemovedRecordings = saved.RemovedRecordings ?? empty.RemovedRecordings,
                SvOverrides = saved.SvOverrides ?? empty.SvOverrides,
                Practice = SavedPracticeRange.Restore(saved.Practice),
                DanPractice = saved.DanPractice ?? empty.DanPractice,
                Goals = saved.Goals?.RemoveAll(g => g is not { Valid: true }) ?? []
            };
        }
        catch (Exception e) when (e is JsonException or ArgumentException) { return null; }
    }

    public SongShelves Load()
    {
        try
        {
            Directory.CreateDirectory(directory);
            revision = Read(path);
            var saved = Parse(revision);
            if (saved == null)
            {
                var backup = Read(path + ".bak");
                saved = Parse(backup);
                if (saved != null)
                {
                    recovering = true;
                    Notice = "issue.shelves.recovered";
                }
                else if (revision != null || backup != null) throw new InvalidDataException();
            }
            writable = true;
            return saved ?? new([], []);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Notice = "issue.shelves.readonly";
            return new([], []);
        }
    }

    // Called serially on SongHistory's background writer. The lock also covers
    // the revision check so two processes cannot both publish stale snapshots.
    public void Save(SongShelves snapshot)
    {
        if (!writable) return;
        using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        if (Read(path) != revision)
        {
            writable = false;
            throw new IOException("issue.shelves.readonly");
        }
        var next = JsonSerializer.Serialize(snapshot);
        if (recovering && revision != null) Publish(path + ".damaged", revision);
        Publish(path, next);
        revision = next;
        recovering = false;
        Publish(path + ".bak", next);
    }

    private static void Publish(string file, string text)
    {
        string tmp = file + ".tmp";
        try
        {
            File.WriteAllText(tmp, text);
            File.Move(tmp, file, overwrite: true);
        }
        finally { File.Delete(tmp); }
    }
}
