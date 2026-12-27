using Realms;

namespace YokkoNeko.Library;

public sealed record OsuActiveSkin(string Path, string Id, string Name, string Revision)
{
    internal static OsuActiveSkin? Resolve(string file, Realm? db, string? value, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (db != null)
        {
            if (!Guid.TryParse(value, out var id) || id == Guid.Empty) return null;
            return Lazer(file, db, token, id).FirstOrDefault();
        }

        if (value.Equals("Default", StringComparison.OrdinalIgnoreCase) || value == "<default>") return null;
        if (value is "." or ".." || value.EndsWith('.') || value.IndexOfAny([':', '/', '\\', '\0']) >= 0)
            throw new InvalidDataException("issue.skin.missing");
        var root = new DirectoryInfo(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file)!, "Skins"));
        var folder = new DirectoryInfo(System.IO.Path.Combine(root.FullName, value));
        if (!folder.Exists || (root.Attributes | folder.Attributes).HasFlag(FileAttributes.ReparsePoint))
            throw new DirectoryNotFoundException("issue.skin.missing");
        return Stable(folder, token);
    }

    internal static IEnumerable<OsuActiveSkin> Lazer(string file, Realm db, CancellationToken token, Guid? only = null)
    {
        foreach (var row in db.DynamicApi.All("Skin"))
        {
            token.ThrowIfCancellationRequested();
            var skin = row.DynamicApi;
            var id = skin.Get<Guid>("ID");
            if ((only.HasValue && id != only) || skin.Get<bool>("DeletePending")) continue;
            var files = skin.GetList<IEmbeddedObject>("Files");
            if (files.Count == 0) continue;
            ulong revision = 0;
            foreach (var entry in files)
            {
                token.ThrowIfCancellationRequested();
                var data = entry.DynamicApi;
                Add(ref revision, data.Get<string>("Filename"));
                Add(ref revision, data.Get<IRealmObject>("File").DynamicApi.Get<string>("Hash"));
            }
            var name = skin.Get<string>("Name");
            Add(ref revision, name);
            yield return new(file, id.ToString("N"), name, revision.ToString("X"));
        }
    }

    internal static OsuActiveSkin Stable(DirectoryInfo folder, CancellationToken token)
    {
        ulong stamp = 0;
        int count = 0;
        foreach (var asset in folder.EnumerateFiles("*", new EnumerationOptions
        {
            RecurseSubdirectories = true, MaxRecursionDepth = 12, AttributesToSkip = FileAttributes.ReparsePoint
        }))
        {
            token.ThrowIfCancellationRequested();
            if (++count > 20000) throw new InvalidDataException("issue.skin.files");
            Add(ref stamp, asset.FullName);
            stamp ^= (ulong)asset.LastWriteTimeUtc.Ticks ^ (ulong)asset.Length;
        }
        return new(folder.FullName, "", folder.Name, stamp.ToString("X"));
    }

    // Stable across restarts. This is a change hint only, package equality is
    // checked separately against the actual imported assets.
    private static void Add(ref ulong revision, string part)
    {
        foreach (char c in part) revision = unchecked((revision ^ c) * 1099511628211UL);
    }
}
