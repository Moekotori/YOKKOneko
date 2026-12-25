namespace YokkoNeko.Library;

// Explicit Windows import only. Probe known locations without walking Songs,
// lazer's blob store, network shares or the full contents of a drive.
public static class OsuSkinLocations
{
    public static string[] Find(CancellationToken token)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline,
            IgnoreInaccessible = true
        };

        void Packages(string folder)
        {
            if (!Directory.Exists(folder) || !visited.Add(folder)) return;
            foreach (string file in Directory.EnumerateFiles(folder, "*.osk", options))
            {
                token.ThrowIfCancellationRequested();
                found.Add(file);
            }
            foreach (string file in Directory.EnumerateFiles(folder, "Skins.zip", options))
                found.Add(file);
        }

        void Client(string folder)
        {
            token.ThrowIfCancellationRequested();
            if (!Directory.Exists(folder)) return;
            string skins = Path.Combine(folder, "Skins");
            if (Directory.Exists(skins))
            {
                Packages(skins);
                foreach (string skin in Directory.EnumerateDirectories(skins, "*", options))
                {
                    token.ThrowIfCancellationRequested();
                    if (File.Exists(Path.Combine(skin, "skin.ini")) ||
                        Directory.EnumerateFiles(skin, "mania-note*", options).Any())
                        found.Add(skin);
                    Packages(skin);
                }
            }
            Packages(Path.Combine(folder, "Exports"));
            Packages(Path.Combine(folder, "Downloads"));
            if (Directory.Exists(Path.Combine(folder, "files")))
            {
                string main = Path.Combine(folder, "client.realm");
                if (File.Exists(main)) found.Add(main);
                else
                    foreach (string db in Directory.EnumerateFiles(folder, "client_*.realm", options))
                        found.Add(db);
            }
            string storage = Path.Combine(folder, "storage.ini");
            if (File.Exists(storage))
            {
                string moved = LibraryPaths.ResolveRoot(storage);
                if (File.Exists(moved) && LibraryPaths.IsLazerDatabase(moved))
                {
                    found.Add(moved);
                    Packages(Path.Combine(Path.GetDirectoryName(moved)!, "Exports"));
                }
            }
        }

        void Probe(string folder, Action<string> action)
        {
            try { action(folder); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                or ArgumentException or NotSupportedException) { /* A stale install must not hide other clients. */ }
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] roots = [Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), home,
            .. DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed).Select(d => d.Name)];
        foreach (string root in roots.Where(Directory.Exists))
            foreach (string name in new[] { "osu!", "osu", "osumania", "osu!mania", "osu!lazer", "osu-Ez2Lazer" })
                Probe(Path.Combine(root, name), Client);

        Probe(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Packages);
        Probe(Path.Combine(home, "Downloads"), Packages);
        string cloud = Environment.GetEnvironmentVariable("OneDrive") ?? Path.Combine(home, "OneDrive");
        if (Path.IsPathFullyQualified(cloud) && !cloud.StartsWith(@"\\"))
        {
            Probe(cloud, Packages);
            Probe(Path.Combine(cloud, "音游"), Packages);
        }
        return found.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
