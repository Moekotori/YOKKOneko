namespace YokkoNeko.Library;

internal static class LibraryPaths
{
    public static string CollectionOwner(string selected, string root)
    {
        if (IsStableFile(selected)) return Path.GetDirectoryName(selected)!;
        if (selected != root || Path.GetDirectoryName(root) is not { } parent) return selected;
        if (Path.GetFileName(root).Equals("Songs", StringComparison.OrdinalIgnoreCase)) return parent;
        // A named Songs replacement immediately under stable can be selected
        // directly. Never inherit an unrelated parent database or walk ancestors.
        if (!IsStableRoot(root) && IsStableRoot(parent))
        {
            try
            {
                if (string.Equals(root, StableSongs(parent), OperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return parent;
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
        return selected;
    }

    internal static bool IsStableRoot(string path) => File.Exists(Path.Combine(path, "osu!.db")) ||
        File.Exists(Path.Combine(path, "osu!.exe")) || File.Exists(Path.Combine(path, "collection.db"));

    public static bool IsLibraryFile(string path) => IsStableFile(path) || IsLazerDatabase(path) ||
        Path.GetFileName(path).Equals("storage.ini", StringComparison.OrdinalIgnoreCase);

    internal static bool IsStableFile(string path) =>
        Path.GetFileName(path).Equals("osu!.db", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(path).Equals("osu!.exe", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(path).Equals("collection.db", StringComparison.OrdinalIgnoreCase);

    public static string ResolveRoot(string path)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (IsStableFile(root)) return StableSongs(Path.GetDirectoryName(root)!);
        if (Path.GetFileName(root).Equals("files", StringComparison.OrdinalIgnoreCase) &&
            Path.GetDirectoryName(root) is { } parent && LazerDatabase(parent) is { } adjacent)
            return adjacent;
        bool storage = Path.GetFileName(root).Equals("storage.ini", StringComparison.OrdinalIgnoreCase);
        if (storage) root = Path.GetDirectoryName(root)!;
        if (!Directory.Exists(root)) return root;
        var redirect = new FileInfo(Path.Combine(root, "storage.ini"));
        if (redirect is { Exists: true, Length: > 0 and <= 65536 } &&
            !redirect.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            foreach (string line in File.ReadLines(redirect.FullName))
            {
                int equals = line.IndexOf('=');
                if (equals <= 0 || !line[..equals].Trim().Equals("FullPath", StringComparison.OrdinalIgnoreCase))
                    continue;
                string target = line[(equals + 1)..].Trim().Trim('"');
                if (target.Length == 0) break;
                if (Path.IsPathFullyQualified(target) && !target.StartsWith(@"\\") && !target.StartsWith("//") &&
                    LazerDatabase(Path.GetFullPath(target)) is { } moved) return moved;
                throw new InvalidDataException("issue.lazer.storage");
            }
        }
        if (LazerDatabase(root) is { } database) return database;
        if (storage) throw new InvalidDataException("issue.lazer.missing");

        return StableSongs(root);
    }

    internal static string? StableProfile(string root) =>
        Directory.EnumerateFiles(root, "osu!.*.cfg")
            .OrderByDescending(file => Path.GetFileName(file).Equals($"osu!.{Environment.UserName}.cfg",
                StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();

    private static string StableSongs(string root)
    {
        var config = StableProfile(root);
        if (config != null)
        {
            foreach (var line in File.ReadLines(config))
            {
                int equals = line.IndexOf('=');
                if (equals < 0 || !line[..equals].Trim().Equals("BeatmapDirectory", StringComparison.OrdinalIgnoreCase))
                    continue;
                string value = Environment.ExpandEnvironmentVariables(line[(equals + 1)..].Trim().Trim('"'));
                if (value.Length > 0) return Path.TrimEndingDirectorySeparator(Path.GetFullPath(value, root));
            }
        }
        string songs = Path.Combine(root, "Songs");
        return config != null || File.Exists(Path.Combine(root, "osu!.exe")) || File.Exists(Path.Combine(root, "osu!.db"))
            || (Directory.Exists(songs) && File.Exists(Path.Combine(root, "collection.db")))
            ? songs : root;
    }

    public static bool IsLazerDatabase(string path)
    {
        string name = Path.GetFileName(path);
        return name.Equals("client.realm", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("client_", StringComparison.OrdinalIgnoreCase) &&
               name.EndsWith(".realm", StringComparison.OrdinalIgnoreCase);
    }

    private static string? LazerDatabase(string root)
    {
        string main = Path.Combine(root, "client.realm");
        if (File.Exists(main)) return main;
        if (Directory.Exists(Path.Combine(root, "files")))
        {
            string[] variants = Directory.EnumerateFiles(root, "client_*.realm").Take(2).ToArray();
            if (variants.Length == 1) return variants[0];
            if (variants.Length > 1) throw new InvalidDataException("issue.lazer.multiple");
        }
        return File.Exists(main + ".lock") || Directory.Exists(main + ".management") ? main : null;
    }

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
