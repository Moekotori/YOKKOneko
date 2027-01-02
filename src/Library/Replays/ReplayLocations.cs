using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Discovery;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Replays;

public sealed record ReplayCandidate(string Path, string Name, string? Title = null, string? Difficulty = null);

// Windows discovery probes known folders only. Recursion is limited to named
// replay folders and directories the user explicitly selected for import.
public sealed class ReplayLocations
{
    public const int Limit = 50_000;
    private readonly Dictionary<string, ReplayCandidate> files = new(LibrarySources.Paths);
    private readonly HashSet<string> visited = new(LibrarySources.Paths);
    private readonly List<string> errors = [];
    private readonly CancellationToken token;
    public IReadOnlyCollection<ReplayCandidate> Files => files.Values;
    public int Unavailable { get; private set; }
    public IReadOnlyList<string> Errors => errors;
    public bool Truncated { get; private set; }

    private ReplayLocations(CancellationToken token) => this.token = token;

    public static ReplayLocations Select(IEnumerable<string> paths, CancellationToken token = default)
    {
        var result = new ReplayLocations(token);
        result.Selected(paths);
        return result;
    }

    private void Selected(IEnumerable<string> paths)
    {
        foreach (string raw in paths)
        {
            token.ThrowIfCancellationRequested();
            if (Truncated) break;
            try
            {
                string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw));
                if (LibraryPaths.IsLazerDatabase(path) && File.Exists(path)) Lazer(path);
                else if (Directory.Exists(path))
                {
                    if (OsuLibraryLocations.Describe(path) is { } osu) Osu(osu);
                    else DirectoryFiles(path, 10);
                }
                else if (File.Exists(path) && ReplayReader.Supports(path)) Add(new(path, Path.GetFileName(path)));
                else Issue(path, "issue.replay.source");
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { Issue(raw, Runtime.FailureReason.Describe(e)); }
        }
    }

    private void Issue(string path, string message)
    {
        Unavailable++;
        if (errors.Count < 5)
            errors.Add(Core.Issue.With("issue.file", Path.GetFileName(path), message));
    }

    public static ReplayLocations Discover(IEnumerable<string> libraries, bool defaults,
        CancellationToken token = default, IEnumerable<string>? folders = null)
    {
        var result = new ReplayLocations(token);
        if (folders != null) result.Selected(folders);
        foreach (string source in libraries)
        {
            token.ThrowIfCancellationRequested();
            if (result.Truncated) break;
            try
            {
                if (!Path.IsPathFullyQualified(source)) continue;
                string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
                if (OsuLibraryLocations.Describe(path) is { } osu) result.Osu(osu);
                if (File.Exists(path) && Path.GetDirectoryName(path) is { } container) path = container;
                if (!Directory.Exists(path)) continue;
                result.Game(path);
                if (Directory.Exists(Path.Combine(path, "steamapps"))) result.Steam(path);
                if (Path.GetDirectoryName(path) is { } set &&
                    Path.GetFileName(set).Equals("Songs", StringComparison.OrdinalIgnoreCase)) path = set;
                if (Path.GetFileName(path).Equals("Songs", StringComparison.OrdinalIgnoreCase) &&
                    Path.GetDirectoryName(path) is { } parent) result.Game(parent);
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { result.Issue(source, Runtime.FailureReason.Describe(e)); }
        }
        if (!result.Truncated && defaults && OperatingSystem.IsWindows()) result.Windows();
        return result;
    }

    private void Windows()
    {
        foreach (var osu in OsuLibraryLocations.Find([], token)) Osu(osu);
        foreach (var directory in OsuInstallations.Candidates())
            if (Directory.Exists(directory)) Game(directory);
        var roots = new HashSet<string>(LibrarySources.Paths)
        {
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };
        foreach (var drive in DriveInfo.GetDrives())
            if (drive.DriveType == DriveType.Fixed)
            {
                roots.Add(drive.Name);
                roots.Add(Path.Combine(drive.Name, "Games"));
            }
        foreach (string root in roots)
        {
            token.ThrowIfCancellationRequested();
            if (!Path.IsPathFullyQualified(root) || root.StartsWith(@"\\") || !Directory.Exists(root)) continue;
            Games(root);
            Steam(Path.Combine(root, "Steam"));
            Steam(Path.Combine(root, "SteamLibrary"));
        }
    }

    private void Steam(string path)
    {
        try { ClientSettings.Steam(path, Games, token); }
        catch (Exception e) when (ScanBuilder.FileError(e)) { Issue(path, Runtime.FailureReason.Describe(e)); }
    }

    private void Games(string root)
    {
        foreach (string name in new[] { "Quaver", "Malody", "Malody V", "MalodyV", "Etterna", "beatoraja", "Yokko" })
        {
            string path = Path.Combine(root, name);
            if (Directory.Exists(path)) Game(path);
        }
    }

    private void Osu(OsuLibraryLocation osu)
    {
        if (osu.Client == OsuClient.Lazer)
        {
            Lazer(osu.Target);
            DirectoryFiles(Path.Combine(Path.GetDirectoryName(osu.Target)!, "exports"), 0);
        }
        else Game(LibraryPaths.CollectionOwner(osu.Path, osu.Target));
    }

    private void Game(string root)
    {
        token.ThrowIfCancellationRequested();
        if (Truncated || !visited.Add(root)) return;
        foreach (var folder in new[] { "Replays", "Replay", "Data/r", "Data/Replay", "Data/Replays", "Save/InputData", "InputData" })
            DirectoryFiles(Path.Combine(root, folder.Replace('/', Path.DirectorySeparatorChar)), 6);
        try
        {
            if (ClientSettings.Quaver(root, token, "ReplayDirectory") is { } custom) DirectoryFiles(custom, 6, quaverOnly: true);
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { Issue(root, Runtime.FailureReason.Describe(e)); }
        string profiles = Path.Combine(root, "player");
        if (!Directory.Exists(profiles)) return;
        try
        {
            foreach (var profile in Directory.EnumerateDirectories(profiles, "*", Options(0)).Take(256))
            {
                DirectoryFiles(Path.Combine(profile, "replay"), 1);
                DirectoryFiles(Path.Combine(profile, "replaylog"), 3);
            }
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { Issue(profiles, Runtime.FailureReason.Describe(e)); }
    }

    private void Lazer(string database)
    {
        if (Truncated || !visited.Add(database)) return;
        try { LazerReplays.Collect(database, Add, token); }
        catch (Exception e) when (ScanBuilder.FileError(e)) { Issue(database, Runtime.FailureReason.Describe(e)); }
    }

    private static EnumerationOptions Options(int depth) => new()
    {
        RecurseSubdirectories = depth > 0, MaxRecursionDepth = depth,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline, IgnoreInaccessible = true
    };

    private void DirectoryFiles(string directory, int depth, bool quaverOnly = false)
    {
        token.ThrowIfCancellationRequested();
        if (Truncated || !Directory.Exists(directory)) return;
        try
        {
            if ((File.GetAttributes(directory) & (FileAttributes.Offline | FileAttributes.ReparsePoint)) != 0) return;
            int examined = 0;
            foreach (string path in Directory.EnumerateFiles(directory, "*", Options(depth)))
            {
                token.ThrowIfCancellationRequested();
                if (++examined > 200_000) { Truncated = true; return; }
                if (quaverOnly && !path.EndsWith(".qr", StringComparison.OrdinalIgnoreCase)) continue;
                if (ReplayReader.Supports(path) && !Add(new(path, Path.GetFileName(path)))) return;
            }
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { Issue(directory, Runtime.FailureReason.Describe(e)); }
    }

    private bool Add(ReplayCandidate file)
    {
        if (files.Count == Limit) { Truncated = true; return false; }
        files.TryAdd(file.Path, file);
        return true;
    }
}
