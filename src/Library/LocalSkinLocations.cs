namespace YokkoNeko.Library;

// Invoked only by the Windows "Import local skins" command. Never scan a
// client's Songs folder or import unrelated SMZIP chart packs from Downloads.
public static class LocalSkinLocations
{
    public static string[] Find(CancellationToken token)
    {
        var items = new HashSet<string>(OsuSkinLocations.Find(token), StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline,
            IgnoreInaccessible = true
        };
        void Probe(string folder, bool packagesOnly = false)
        {
            token.ThrowIfCancellationRequested();
            if (!Directory.Exists(folder)) return;
            try
            {
                foreach (string package in Directory.EnumerateFiles(folder, "*.qs", options))
                {
                    token.ThrowIfCancellationRequested();
                    items.Add(package);
                }
                if (packagesOnly) return;
                foreach (string skin in Directory.EnumerateDirectories(folder, "*", options))
                {
                    token.ThrowIfCancellationRequested();
                    if (File.Exists(Path.Combine(skin, "skin.ini")) || File.Exists(Path.Combine(skin, "skin.yml"))) items.Add(skin);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Probe(Path.Combine(home, "Downloads"), true);
        Probe(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), true);
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            home, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };
        foreach (var drive in DriveInfo.GetDrives())
            if (drive.DriveType == DriveType.Fixed)
            {
                roots.Add(drive.Name);
                roots.Add(Path.Combine(drive.Name, "Games"));
            }
        foreach (var root in roots)
        {
            if (!Path.IsPathFullyQualified(root) || root.StartsWith(@"\\") || !Directory.Exists(root)) continue;
            Probe(Path.Combine(root, "Quaver", "Skins"));
            string notes = Path.Combine(root, "Etterna", "NoteSkins");
            if (Directory.Exists(notes)) items.Add(notes);
            foreach (string library in new[] { "Steam", "SteamLibrary" })
            {
                string apps = Path.Combine(root, library, "steamapps");
                Probe(Path.Combine(apps, "common", "Quaver", "Skins"));
                Probe(Path.Combine(apps, "workshop", "content", "980610"));
            }
        }
        return items.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
