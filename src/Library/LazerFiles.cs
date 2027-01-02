using Realms;

namespace YokkoNeko.Library;

// Resolve only the preview assets of the current set. Stop walking the potentially
// large keysound list as soon as all requested names have been found.
internal sealed class LazerFiles(string root)
{
    private readonly Dictionary<string, LibraryFile?> assets = new(StringComparer.OrdinalIgnoreCase);

    public void Request(string? name)
    {
        if (LibraryPaths.RelativeName(name) is { } path) assets.TryAdd(path, null);
    }

    public void Resolve(DynamicObjectApi set, CancellationToken token, LazerDelta? delta)
    {
        int remaining = assets.Count;
        if (remaining == 0) return;
        foreach (var item in set.GetList<IEmbeddedObject>("Files"))
        {
            token.ThrowIfCancellationRequested();
            var usage = item.DynamicApi;
            if (LibraryPaths.RelativeName(usage.Get<string>("Filename")) is not { } name ||
                !assets.TryGetValue(name, out var existing) || existing != null) continue;
            if (usage.Get<IRealmObject>("File") is not { } file ||
                Blob(file.DynamicApi.Get<string>("Hash")) is not { } path) continue;
            var asset = delta?.Asset(path);
            if (asset == null && !File.Exists(path)) continue;
            assets[name] = asset ?? new LibraryFile(path);
            if (--remaining == 0) break;
        }
    }

    public LibraryFile? Get(string? name) => LibraryPaths.RelativeName(name) is { } path
        ? assets.GetValueOrDefault(path) : null;
    public IEnumerable<string> Names => assets.Keys;

    public LibraryFile? FindCover(DynamicObjectApi set, CancellationToken token, bool convertedBms)
    {
        // Don't walk an entire keysound bank looking for optional artwork.
        var files = set.GetList<IEmbeddedObject>("Files");
        int limit = Math.Min(files.Count, 128);
        int best = -1;
        LibraryFile? cover = null;
        // Some BMS conversions contain only .osu files, a rendered track and one unnamed still.
        bool simple = convertedBms && files.Count <= limit;
        int images = 0;
        for (int i = 0; i < limit; i++)
        {
            token.ThrowIfCancellationRequested();
            var usage = files[i].DynamicApi;
            if (LibraryPaths.RelativeName(usage.Get<string>("Filename")) is not { } name || name.Contains('/'))
            {
                simple = false;
                continue;
            }
            int rank = OsuCover.Priority(name);
            if (rank < 0)
            {
                if (simple && Path.GetExtension(name).ToLowerInvariant() is not (".osu" or ".ogg" or ".mp3"))
                    simple = false;
                continue;
            }
            images++;
            if (rank <= best || rank == 0 && !simple) continue;
            if (usage.Get<IRealmObject>("File") is not { } file ||
                Blob(file.DynamicApi.Get<string>("Hash")) is not { } path || !File.Exists(path)) continue;
            cover = new(path);
            best = rank;
        }
        return best > 0 || simple && images == 1 ? cover : null;
    }

    // Reopen only the selected set. Retaining every sample name during a library scan
    // would keep large parts of the Realm file index alive in managed memory.
    public static LazerFiles? ForPlay(IndexedChart chart, CancellationToken token)
    {
        if (chart.LazerDatabase is not { } dbPath || chart.LazerSetId is not { } id) return null;
        try
        {
            using var db = Realm.GetInstance(new RealmConfiguration(dbPath) { IsReadOnly = true, IsDynamic = true });
            var set = db.DynamicApi.All("BeatmapSet").Filter("ID == $0", id).AsEnumerable().FirstOrDefault();
            if (set == null) return null;
            var result = new LazerFiles(Path.GetDirectoryName(dbPath)!);
            foreach (var entry in set.DynamicApi.GetList<IEmbeddedObject>("Files"))
            {
                token.ThrowIfCancellationRequested();
                if (result.assets.Count >= 100_000) break;
                var usage = entry.DynamicApi;
                if (LibraryPaths.RelativeName(usage.Get<string>("Filename")) is not { } name) continue;
                if (usage.Get<IRealmObject>("File") is { } file &&
                    result.Blob(file.DynamicApi.Get<string>("Hash")) is { } path) result.assets.TryAdd(name, new(path));
            }
            return result;
        }
        catch (Exception e) when (e is Realms.Exceptions.RealmException or InvalidOperationException ||
                                   ScanBuilder.FileError(e)) { return null; }
    }

    public string? Blob(string hash) =>
        hash is { Length: 64 } && hash.AsSpan().IndexOfAnyExcept("0123456789abcdefABCDEF") < 0
            ? Path.Combine(root, "files", hash[..1], hash[..2], hash) : null;
}
