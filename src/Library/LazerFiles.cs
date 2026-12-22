using Realms;

namespace YokkoNeko.Library;

// Resolve only the preview assets of the current set. Stop walking the potentially
// large keysound list as soon as all requested names have been found.
internal sealed class LazerFiles(string root)
{
    private readonly Dictionary<string, LibraryFile?> assets = new(StringComparer.OrdinalIgnoreCase);

    public void Request(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name)) assets.TryAdd(name.Replace('\\', '/'), null);
    }

    public void Resolve(DynamicObjectApi set, CancellationToken token)
    {
        int remaining = assets.Count;
        if (remaining == 0) return;
        foreach (var item in set.GetList<IEmbeddedObject>("Files"))
        {
            token.ThrowIfCancellationRequested();
            var usage = item.DynamicApi;
            string name = usage.Get<string>("Filename").Replace('\\', '/');
            if (!assets.ContainsKey(name)) continue;
            string hash = usage.Get<IRealmObject>("File").DynamicApi.Get<string>("Hash");
            if (Blob(hash) is { } path && File.Exists(path))
                assets[name] = new LibraryFile(path);
            if (--remaining == 0) break;
        }
    }

    public LibraryFile? Get(string? name) => name == null ? null : assets.GetValueOrDefault(name.Replace('\\', '/'));

    // Reopen only the selected set. Retaining every sample name during a library scan
    // would keep large parts of the Realm file index alive in managed memory.
    public static LazerFiles? ForSamples(IndexedChart chart, IEnumerable<string> names, CancellationToken token)
    {
        if (chart.LazerDatabase is not { } dbPath || chart.LazerSetId is not { } id) return null;
        try
        {
            using var db = Realm.GetInstance(new RealmConfiguration(dbPath) { IsReadOnly = true, IsDynamic = true });
            var set = db.DynamicApi.All("BeatmapSet").Filter("ID == $0", id).AsEnumerable().FirstOrDefault();
            if (set == null) return null;
            var result = new LazerFiles(Path.GetDirectoryName(dbPath)!);
            foreach (string name in names) result.Request(name);
            result.Resolve(set.DynamicApi, token);
            return result;
        }
        catch (Exception e) when (e is Realms.Exceptions.RealmException or InvalidOperationException ||
                                   ScanBuilder.FileError(e)) { return null; }
    }

    public string? Blob(string hash) =>
        hash is { Length: 64 } && hash.AsSpan().IndexOfAnyExcept("0123456789abcdefABCDEF") < 0
            ? Path.Combine(root, "files", hash[..1], hash[..2], hash) : null;
}
