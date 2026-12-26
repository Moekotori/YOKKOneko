namespace YokkoNeko.Library;

// Probe known folders on demand, never crawl a drive or the client's song files.
internal static class OsuInstallations
{
    private static readonly string[] Names =
        ["osu!", "osu", "osumania", "osu!mania", "osu!lazer", "osu-Ez2Lazer"];

    public static IEnumerable<string> Candidates()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
        if (OperatingSystem.IsWindows())
            foreach (var drive in DriveInfo.GetDrives())
                if (drive.DriveType == DriveType.Fixed)
                {
                    roots.Add(drive.Name);
                    roots.Add(Path.Combine(drive.Name, "Games"));
                }
        foreach (string root in roots)
        {
            if (!Path.IsPathFullyQualified(root) || root.StartsWith(@"\\") || !Directory.Exists(root)) continue;
            foreach (string name in Names) yield return Path.Combine(root, name);
        }
    }
}
