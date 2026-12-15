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

    public string? Blob(string hash) =>
        hash is { Length: 64 } && hash.AsSpan().IndexOfAnyExcept("0123456789abcdefABCDEF") < 0
            ? Path.Combine(root, "files", hash[..1], hash[..2], hash) : null;
}
