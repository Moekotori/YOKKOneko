using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Discovery;

public sealed record LocalLibrary(string Name, string Path, string Target, int SourceIndex);

// Discovery describes the chart directories; mounting and watching them belong to MountedSongs.
public static class LocalLibraries
{
    public static LocalLibrary[] Find(string[] sources, string profile, string custom,
        Func<string, CancellationToken, IEnumerable<string>>? database, CancellationToken token)
    {
        var found = new Dictionary<string, LocalLibrary>(LibrarySources.Paths);
        foreach (var osu in OsuLibraryLocations.Find(sources, token)) AddOsu(osu);
        if (OperatingSystem.IsWindows())
        {
            var places = new HashSet<string>(LibrarySources.Paths);
            if (custom.Length > 0 && Probe(custom)) ClientBookmarks.Remember(profile, custom);
            foreach (var path in ClientBookmarks.Read(profile)) Probe(path);
            foreach (var path in ClientInstallations.Find(token)) Probe(path);
            foreach (var source in sources)
            {
                if (!ClientInstallations.Local(source)) continue;
                Probe(source);
                if (Path.GetDirectoryName(source) is { } parent) Probe(parent);
            }

            bool Probe(string path)
            {
                token.ThrowIfCancellationRequested();
                if (!ClientInstallations.Local(path) || Path.GetDirectoryName(path) == null ||
                    !places.Add(path) || !Directory.Exists(path)) return false;
                int count = found.Count;
                try
                {
                    if (OsuLibraryLocations.Describe(path) is { } osu) AddOsu(osu);
                    else ProbeClient(path, Add, database, token);
                }
                catch (Exception e) when (ScanBuilder.FileError(e)) { }
                return count != found.Count;
            }
        }
        return found.Values.OrderBy(item => item.Name).ThenBy(item => item.Target, LibrarySources.Paths).ToArray();

        void AddOsu(OsuLibraryLocation item) =>
            found.TryAdd(item.Target, new(item.Client == OsuClient.Lazer ? "osu!lazer" : "osu!stable",
                item.Path, item.Target, item.SourceIndex));

        void Add(string name, string folder)
        {
            if (!ClientInstallations.Local(folder) || Path.GetDirectoryName(folder) == null || !Directory.Exists(folder)) return;
            var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            if (found.TryGetValue(target, out var previous))
            {
                if (!previous.Name.Split(" / ").Contains(name) && name != "BMS")
                    found[target] = previous with { Name = previous.Name == "BMS" ? name : previous.Name + " / " + name };
                return;
            }
            int index = Array.FindIndex(sources, s => LibrarySources.Paths.Equals(s, target));
            found[target] = new(name, target, target, index);
        }
    }

    internal static void ProbeClient(string root, Action<string, string> add,
        Func<string, CancellationToken, IEnumerable<string>>? database, CancellationToken token)
    {
        if (Path.GetFileName(root).Equals("LR2files", StringComparison.OrdinalIgnoreCase))
            root = Path.GetDirectoryName(root)!;
        BmsFolders.Probe(root, add, database, token);
        bool Named(string name) => Path.GetFileName(root).StartsWith(name, StringComparison.OrdinalIgnoreCase);
        bool Has(string file) => File.Exists(Path.Combine(root, file));
        void Songs(string name, string folder) => add(name, Path.Combine(root, folder));
        if (Named("Quaver") || Has("Quaver.exe"))
        {
            var custom = ClientSettings.Quaver(root, token, "SongDirectory");
            if (custom != null && Directory.Exists(custom)) add("Quaver", custom);
            else Songs("Quaver", "Songs");
        }
        if (Named("Etterna") || Has("Program/Etterna.exe")) Songs("Etterna", "Songs");
        if (Named("StepMania") || Has("Program/StepMania.exe")) Songs("StepMania", "Songs");
        if (Named("OutFox") || Named("Project OutFox")) Songs("OutFox", "Songs");
        if (Named("Malody") || Has("Malody.exe"))
            foreach (var name in new[] { "beatmap", "beatmaps", "Songs", "data/beatmap" }) Songs("Malody", name);
        if (Named("O2Jam")) Songs("O2Jam", "Music");
        if (Named("DJMAX")) Songs("DJMAX", "Songs");
        if (Named("BMS") && !Has("config_sys.json") && !Directory.Exists(Path.Combine(root, "LR2files")) &&
            ContainsBms(root, token)) add("BMS", root);
    }

    private static bool ContainsBms(string path, CancellationToken token)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline, IgnoreInaccessible = true };
        foreach (var file in Directory.EnumerateFileSystemEntries(path, "*", options).Take(512))
        {
            token.ThrowIfCancellationRequested();
            if (Path.GetExtension(file).ToLowerInvariant() is ".bms" or ".bme" or ".bml" or ".bmson" or ".pms")
                return true;
        }
        return false;
    }
}
