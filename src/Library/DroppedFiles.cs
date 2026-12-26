using System.IO.Compression;
using YokkoNeko.Import;
using YokkoNeko.Import.Replays;
using YokkoNeko.Import.Skins;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library;

// Inspect names only. The selected importer remains responsible for parsing the contents.
public sealed record DroppedFiles(string[] Songs, string[] Skins, string Replay, int Skipped)
{
    public static DroppedFiles Identify(IEnumerable<string> paths, CancellationToken token)
    {
        var seen = new HashSet<string>(LibrarySources.Paths);
        List<string> songs = [], skins = [];
        string replay = "";
        int skipped = 0;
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
                    (IsSkinDirectory(path, token) ? skins : songs).Add(path);
                    continue;
                }
                if (!File.Exists(path)) { skipped++; continue; }
                var extension = Path.GetExtension(path).ToLowerInvariant();
                if (ReplayReader.Supports(path))
                {
                    if (replay.Length == 0) replay = path;
                    else skipped++;
                }
                else if (extension is ".osk" or ".qs" || SkinSource.IsConfiguration(Path.GetFileName(path)) ||
                    (extension is ".zip" or ".smzip") && IsSkinArchive(path, token))
                    skins.Add(path);
                else if (ChartReader.IsPlayableFormat(extension) || ChartArchive.IsPackage(extension) ||
                    extension == ".osb" || LibraryPaths.IsLibraryFile(path))
                    songs.Add(path);
                else skipped++;
            }
            catch (Exception e) when (ScanBuilder.FileError(e)) { skipped++; }
        }
        return new([.. songs], [.. skins], replay, skipped);
    }

    private static bool IsSkinDirectory(string path, CancellationToken token)
    {
        if (File.Exists(Path.Combine(path, "skin.ini"))) return true;
        // Do not walk a stable installation's Skins or a lazer content-addressed store.
        if (Path.GetFileName(path).Equals("Songs", StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(path).Equals("files", StringComparison.OrdinalIgnoreCase) ||
            File.Exists(Path.Combine(path, "osu!.db")) || File.Exists(Path.Combine(path, "osu!.exe")) ||
            File.Exists(Path.Combine(path, "storage.ini")) || File.Exists(Path.Combine(path, "client.realm")) ||
            Directory.Exists(Path.Combine(path, "files")) && Directory.EnumerateFiles(path, "client_*.realm").Any())
            return false;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, MaxRecursionDepth = 12, AttributesToSkip = FileAttributes.ReparsePoint
        };
        return LooksLikeSkin(Directory.EnumerateFileSystemEntries(path, "*", options)
            .Take(20_000).Select(p => Path.GetFileName(p)), token);
    }

    private static bool IsSkinArchive(string path, CancellationToken token)
    {
        using var zip = ZipFile.OpenRead(path);
        return zip.Entries.Count <= 20_000 && LooksLikeSkin(zip.Entries.Select(e => e.Name), token);
    }

    private static bool LooksLikeSkin(IEnumerable<string> names, CancellationToken token)
    {
        bool skin = false;
        foreach (string name in names)
        {
            token.ThrowIfCancellationRequested();
            var extension = Path.GetExtension(name.AsSpan());
            if (ChartReader.IsPlayableFormat(extension) || ChartArchive.IsPackage(extension)) return false;
            skin |= SkinSource.IsConfiguration(name) || SkinSource.IsNoteAsset(name);
        }
        return skin;
    }
}
