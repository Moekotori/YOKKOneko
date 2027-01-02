namespace YokkoNeko.Library.Discovery;

// Only follow local directory entries in a known client's small text settings.
// Never crawl Steam's common folder or treat a drive root as a song or replay folder.
internal static class ClientSettings
{
    public static void Steam(string root, Action<string> probe, CancellationToken token)
    {
        var apps = Path.Combine(root, "steamapps");
        if (!Directory.Exists(apps)) return;
        probe(Path.Combine(apps, "common"));
        string path = Path.Combine(apps, "libraryfolders.vdf");
        if (!Small(path)) return;
        int left = 64;
        foreach (string raw in File.ReadLines(path))
        {
            token.ThrowIfCancellationRequested();
            var line = raw.AsSpan().Trim();
            if (!line.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase)) continue;
            var value = line[6..].Trim();
            if (value.Length is < 3 or > 1024 || value[0] != '"' || value[^1] != '"') continue;
            string folder = value[1..^1].ToString().Replace(@"\\", @"\");
            if (!Local(folder)) continue;
            probe(Path.Combine(folder, "steamapps", "common"));
            if (--left == 0) break;
        }
    }

    public static string? Quaver(string root, CancellationToken token, string setting)
    {
        string path = Path.Combine(root, "quaver.cfg");
        if (!Small(path) || !Path.GetFileName(root).Equals("Quaver", StringComparison.OrdinalIgnoreCase) &&
            !File.Exists(Path.Combine(root, "Quaver.exe"))) return null;
        bool config = false;
        foreach (string raw in File.ReadLines(path))
        {
            token.ThrowIfCancellationRequested();
            var line = raw.AsSpan().Trim();
            if (line.StartsWith("["))
                config = line.Equals("[Config]", StringComparison.OrdinalIgnoreCase);
            int equal = line.IndexOf('=');
            if (!config || equal <= 0 || !line[..equal].Trim().Equals(setting, StringComparison.OrdinalIgnoreCase))
                continue;
            string folder = line[(equal + 1)..].Trim().Trim('"').ToString();
            if (folder.Length is 0 or > 1024) return null;
            folder = Path.GetFullPath(folder, root);
            return Local(folder) && Path.GetDirectoryName(folder) != null ? folder : null;
        }
        return null;
    }

    private static bool Local(string path) => Path.IsPathFullyQualified(path) &&
        !path.StartsWith(@"\\") && !path.StartsWith("//");

    private static bool Small(string path) => new FileInfo(path) is { Exists: true, Length: > 0 and <= 1024 * 1024 } file &&
        (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) == 0;
}
