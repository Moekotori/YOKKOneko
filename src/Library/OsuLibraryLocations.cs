namespace YokkoNeko.Library;

public enum OsuClient { Stable, Lazer }
public sealed record OsuLibraryLocation(OsuClient Client, string Path, string Target, int SourceIndex);

// Preserve the entry point for storage.ini / BeatmapDirectory moves. Compare targets
// to avoid double-mounting an installation, its database and its content directory.
public static class OsuLibraryLocations
{
    private static readonly StringComparer Paths = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static OsuLibraryLocation[] Find(IReadOnlyList<string> sources, CancellationToken token = default)
    {
        var found = new Dictionary<string, OsuLibraryLocation>(Paths);
        for (int i = 0; i < sources.Count; i++) Probe(sources[i], i);
        if (OperatingSystem.IsWindows())
            foreach (string path in OsuInstallations.Candidates()) Probe(path, -1);
        return found.Values.OrderBy(x => x.Client).ThenBy(x => x.Path, Paths).ToArray();

        void Probe(string path, int index)
        {
            token.ThrowIfCancellationRequested();
            if (Describe(path, index) is { } item) found.TryAdd(item.Target, item);
        }
    }

    private static bool Stable(string owner) => File.Exists(Path.Combine(owner, "osu!.db")) ||
        File.Exists(Path.Combine(owner, "osu!.exe")) || File.Exists(Path.Combine(owner, "collection.db"));

    internal static OsuLibraryLocation? Describe(string path, int index = -1)
    {
        try
        {
            string selected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            string name = Path.GetFileName(selected);
            if (Directory.Exists(selected))
            {
                if (name.Equals("Songs", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(selected) is { } parent &&
                    Stable(parent)) return new(OsuClient.Stable, selected, selected, index);
                if (!Stable(selected) && !name.Equals("files", StringComparison.OrdinalIgnoreCase) &&
                    !Directory.Exists(Path.Combine(selected, "files")) &&
                    !File.Exists(Path.Combine(selected, "storage.ini"))) return null;
            }
            else if (!LibraryPaths.IsLibraryFile(selected) || !File.Exists(selected)) return null;
            string target = LibraryPaths.ResolveRoot(selected);
            if (LibraryPaths.IsLazerDatabase(target))
            {
                if (File.Exists(target) && Directory.Exists(Path.Combine(Path.GetDirectoryName(target)!, "files")))
                    return new(OsuClient.Lazer, selected, target, index);
                return null;
            }
            if (!Directory.Exists(target) || !Stable(LibraryPaths.CollectionOwner(selected, target))) return null;
            return new(OsuClient.Stable, selected, target, index);
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { return null; }
    }

    internal static string? ExistingRoot(IReadOnlyList<string> roots, string path)
    {
        if (roots.Count == 0 || Describe(path) is not { } requested) return null;
        foreach (string root in roots)
            if (Paths.Equals(root, requested.Target) || Describe(root) is { } other &&
                other.Client == requested.Client && Paths.Equals(other.Target, requested.Target)) return root;
        return null;
    }
}
