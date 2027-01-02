using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Discovery;

// Inspect a single directory level in known locations. Never recurse through game files here.
internal static class ClientInstallations
{
    internal static IEnumerable<string> Find(CancellationToken token)
    {
        var places = new HashSet<string>(LibrarySources.Paths)
        {
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        foreach (var drive in DriveInfo.GetDrives())
            if (drive.DriveType == DriveType.Fixed)
                foreach (var name in new[] { "", "Games", "Game", "音游", "BMS" })
                    places.Add(Path.Combine(drive.Name, name));
        var clients = new HashSet<string>(LibrarySources.Paths);
        foreach (var place in places)
        {
            token.ThrowIfCancellationRequested();
            if (!Local(place) || !Directory.Exists(place)) continue;
            Probe(place);
            foreach (var name in new[] { "Steam", "SteamLibrary" })
                try { ClientSettings.Steam(Path.Combine(place, name), Probe, token); }
                catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
        return clients;

        void Probe(string directory)
        {
            try
            {
                foreach (var entry in Directory.EnumerateDirectories(directory).Take(1024))
                {
                    token.ThrowIfCancellationRequested();
                    var name = Path.GetFileName(entry);
                    if (Prefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) &&
                        (File.GetAttributes(entry) & (FileAttributes.ReparsePoint | FileAttributes.Offline)) == 0)
                        clients.Add(entry);
                }
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
    }

    private static readonly string[] Prefixes = ["LR2", "LunaticRave", "Lunatic Rave", "beatoraja",
        "jaja", "bms", "ruri", "rubato", "Quaver", "StepMania", "Etterna", "Malody", "OutFox", "Project OutFox",
        "O2Jam", "DJMAX", "osu!"];

    internal static bool Local(string path) => Path.IsPathFullyQualified(path) &&
        !path.StartsWith(@"\\") && !path.StartsWith("//");
}
