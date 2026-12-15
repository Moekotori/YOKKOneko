namespace YokkoNeko.Library;

internal static class LibraryPaths
{
    public static string CollectionOwner(string selected, string root) =>
        IsStableFile(selected) ? Path.GetDirectoryName(selected)! :
        selected == root && Path.GetFileName(root).Equals("Songs", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(root)! : selected;

    private static bool IsStableFile(string path) =>
        Path.GetFileName(path).Equals("osu!.db", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(path).Equals("osu!.exe", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(path).Equals("collection.db", StringComparison.OrdinalIgnoreCase);

    public static string ResolveRoot(string path)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (IsStableFile(root)) root = Path.GetDirectoryName(root)!;
        if (Path.GetFileName(root).Equals("files", StringComparison.OrdinalIgnoreCase) &&
            Path.GetDirectoryName(root) is { } parent && IsLazer(parent))
            root = parent;
        if (!Directory.Exists(root)) return root;
        if (IsLazer(root)) return Path.Combine(root, "client.realm");

        // Only interpret settings at an explicitly selected stable installation.
        var config = Directory.EnumerateFiles(root, "osu!.*.cfg")
            .OrderByDescending(file => Path.GetFileName(file).Equals($"osu!.{Environment.UserName}.cfg",
                StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if (config != null)
        {
            foreach (var line in File.ReadLines(config))
            {
                int equals = line.IndexOf('=');
                if (equals < 0 || !line[..equals].Trim().Equals("BeatmapDirectory", StringComparison.OrdinalIgnoreCase))
                    continue;
                string value = Environment.ExpandEnvironmentVariables(line[(equals + 1)..].Trim().Trim('"'));
                if (value.Length > 0) return Path.GetFullPath(value, root);
            }
        }
        string songs = Path.Combine(root, "Songs");
        return config != null || File.Exists(Path.Combine(root, "osu!.exe")) || File.Exists(Path.Combine(root, "osu!.db"))
            || (Directory.Exists(songs) && File.Exists(Path.Combine(root, "collection.db")))
            ? songs : root;
    }

    private static bool IsLazer(string root) =>
        File.Exists(Path.Combine(root, "client.realm")) || File.Exists(Path.Combine(root, "client.realm.lock"))
        || Directory.Exists(Path.Combine(root, "client.realm.management"));

    public static string? RelativeName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string name = path.Replace('\\', '/');
        if (name.StartsWith('/') || name.Contains(':') || name.Contains('\0')) return null;
        if (!name.Contains('/')) return name.EndsWith(' ') || name.EndsWith('.') ? null : name;
        var parts = name.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Any(p => p == ".." || p.EndsWith(' ') || (p != "." && p.EndsWith('.')))) return null;
        string relative = string.Join('/', parts.Where(p => p != "."));
        return relative.Length == 0 ? null : relative;
    }

    public static LibraryFile? LocalAsset(string directory, string name)
    {
        if (!name.Contains('/'))
        {
            var file = new FileInfo(Path.Combine(directory, name));
            return file.Exists && (file.Attributes & FileAttributes.ReparsePoint) == 0 ? new(file.FullName) : null;
        }
        string path = directory;
        foreach (var part in name.Split('/'))
        {
            path = Path.Combine(path, part);
            if (!Path.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                return null;
        }
        return File.Exists(path) ? new LibraryFile(path) : null;
    }
}
