using System.IO.Compression;
using YokkoNeko.Import;
using YokkoNeko.Import.Replays;
using YokkoNeko.Import.Skins;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library;

// Most formats have distinctive names. A bounded check distinguishes beatoraja
// play definitions from arbitrary JSON in other packages and directories.
public sealed record DroppedFiles(string[] Songs, string[] Skins, string Replay, int Skipped)
{
    public string[] Replays { get; init; } = [];

    // Keep the original path for missing-first-volume diagnostics.
    public static string[] GroupVolumes(IEnumerable<string> paths) =>
        paths.DistinctBy(path => Directory.Exists(path) ? path : ArchiveVolumes.Primary(path), LibrarySources.Paths).ToArray();

    public static DroppedFiles Identify(IEnumerable<string> paths, CancellationToken token)
    {
        var seen = new HashSet<string>(LibrarySources.Paths);
        List<string> songs = [], skins = [], replays = [];
        int skipped = 0, jsonBudget = 8 << 20;
        foreach (var raw in paths)
        {
            token.ThrowIfCancellationRequested();
            if (!Path.IsPathFullyQualified(raw)) { skipped++; continue; }
            try
            {
                string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw));
                if (!seen.Add(path)) continue;
                if (Directory.Exists(path))
                {
                    switch (DirectoryKind(path, token))
                    {
                        case Kind.Skins: skins.Add(path); break;
                        case Kind.Replays: replays.Add(path); break;
                        case Kind.Mixed: songs.Add(path); replays.Add(path); break;
                        default: songs.Add(path); break;
                    }
                    continue;
                }
                if (!File.Exists(path)) { skipped++; continue; }
                var primary = ArchiveVolumes.Primary(path);
                if (!LibrarySources.Paths.Equals(path, primary) || ArchiveVolumes.IsNumbered(path) ||
                    path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && ArchiveVolumes.HasParts(path))
                {
                    if (LibrarySources.Paths.Equals(primary, path) || seen.Add(primary))
                        songs.Add(File.Exists(primary) ? primary : path);
                    continue;
                }
                var extension = Path.GetExtension(path).ToLowerInvariant();
                if (ReplayReader.Supports(path)) replays.Add(path);
                else if (extension is ".osk" or ".qs" or ".msz" or ".msp" || SkinSource.IsConfiguration(Path.GetFileName(path)) ||
                    SkinSource.IsPlayJson(path, () => File.OpenRead(path), ref jsonBudget) ||
                    (extension is ".zip" or ".smzip") && IsSkinArchive(path, token))
                    skins.Add(path);
                else if (ChartReader.IsPlayableFormat(extension) || ChartArchive.IsPackage(extension) ||
                    extension == ".osb" || LibraryPaths.IsLibraryFile(path))
                    songs.Add(path);
                else skipped++;
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { skipped++; }
        }
        return new([.. songs], [.. skins], replays.FirstOrDefault() ?? "", skipped) { Replays = [.. replays] };
    }

    private enum Kind { Songs, Skins, Replays, Mixed }

    private static Kind DirectoryKind(string path, CancellationToken token)
    {
        if (File.Exists(Path.Combine(path, "skin.ini"))) return Kind.Skins;
        // Do not walk a stable installation's Skins or a lazer content-addressed store.
        if (Path.GetFileName(path).Equals("Songs", StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(path).Equals("files", StringComparison.OrdinalIgnoreCase) ||
            File.Exists(Path.Combine(path, "osu!.db")) || File.Exists(Path.Combine(path, "osu!.exe")) ||
            File.Exists(Path.Combine(path, "storage.ini")) || File.Exists(Path.Combine(path, "client.realm")) ||
            Directory.Exists(Path.Combine(path, "files")) && Directory.EnumerateFiles(path, "client_*.realm").Any())
            return Kind.Songs;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, MaxRecursionDepth = 12, AttributesToSkip = FileAttributes.ReparsePoint
        };
        bool replay = false, song = false, skin = false;
        int jsonBudget = 8 << 20;
        foreach (string file in Directory.EnumerateFiles(path, "*", options).Take(20_000))
        {
            token.ThrowIfCancellationRequested();
            string name = Path.GetFileName(file);
            var extension = Path.GetExtension(name.AsSpan());
            song |= ChartReader.IsPlayableFormat(extension) || ChartArchive.IsPackage(extension) || ArchiveVolumes.IsNumbered(file);
            replay |= ReplayReader.Supports(name);
            skin = skin || SkinSource.IsConfiguration(name) || SkinSource.IsNoteAsset(name) ||
                !song && SkinSource.IsPlayJson(name, () => File.OpenRead(file), ref jsonBudget);
            if (song && replay) return Kind.Mixed;
        }
        return song ? Kind.Songs : replay ? Kind.Replays : skin ? Kind.Skins : Kind.Songs;
    }

    private static bool IsSkinArchive(string path, CancellationToken token)
    {
        using var zip = ZipFile.OpenRead(path);
        if (zip.Entries.Count > 20_000 || zip.Entries.Any(entry => entry.IsEncrypted)) return false;
        int jsonBudget = 8 << 20;
        bool skin = false;
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            var name = entry.Name;
            var extension = Path.GetExtension(name.AsSpan());
            if (ChartReader.IsPlayableFormat(extension) || ChartArchive.IsPackage(extension)) return false;
            skin = skin || SkinSource.IsConfiguration(name) || SkinSource.IsNoteAsset(name)
                || SkinSource.IsPlayJson(name, entry.Open, ref jsonBudget);
        }
        return skin;
    }
}
