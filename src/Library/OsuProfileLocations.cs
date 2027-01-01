using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library;

public sealed record OsuProfileLocation(OsuClient Client, string File, string Mount, bool Mounted);

// A profile may exist without a chart library. Prefer an explicitly selected user
// file and reuse the library resolver for Songs, storage.ini and versioned Realms.
public static class OsuProfileLocations
{
    public static OsuProfileLocation[] Find(string directory, string preferred, CancellationToken token)
    {
        var roots = LibrarySources.Read(directory).Roots;
        var found = new Dictionary<string, OsuProfileLocation>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in new[] { preferred }.Concat(roots).Concat(OsuInstallations.Candidates()))
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(path)) continue;
            try
            {
                if (Describe(path, roots) is { } item) found.TryAdd(item.File, item);
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
        return found.Values.ToArray();
    }

    public static OsuProfileLocation? Describe(string path, string[] roots)
    {
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        bool cfg = path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);
        if (cfg || Path.GetFileName(path).Equals("game.ini", StringComparison.OrdinalIgnoreCase))
        {
            if (!File.Exists(path)) return null;
            if (!cfg) path = Path.GetDirectoryName(path)!;
        }
        string entry = cfg ? Path.GetDirectoryName(path)! : path;
        var library = OsuLibraryLocations.Describe(entry);
        string? file;
        if (cfg) file = path;
        else if (LibraryPaths.IsLazerDatabase(path)) file = path;
        else if (library?.Client == OsuClient.Lazer) file = library.Target;
        else
        {
            var folder = library != null ? LibraryPaths.CollectionOwner(entry, library.Target) : entry;
            if (!Directory.Exists(folder)) return null;
            file = LibraryPaths.StableProfile(folder);
            if (file == null)
            {
                var resolved = LibraryPaths.ResolveRoot(folder);
                if (!LibraryPaths.IsLazerDatabase(resolved)) return null;
                file = resolved;
            }
        }
        if (!File.Exists(file)) return null;
        var client = LibraryPaths.IsLazerDatabase(file) ? OsuClient.Lazer : OsuClient.Stable;
        string mount = library?.Client == client ? library.Path : "";
        return new(client, file, mount, mount.Length > 0 && OsuLibraryLocations.ExistingRoot(roots, mount) != null);
    }
}
