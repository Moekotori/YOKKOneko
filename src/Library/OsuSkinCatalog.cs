using Realms;

namespace YokkoNeko.Library;

// Store only paths relative to the chosen stable installation or lazer IDs.
// The active preset and the set of available packages have separate lifetimes.
public static class OsuSkinCatalog
{
    private static DirectoryInfo StableRoot(string file) =>
        new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "Skins"));

    internal static void Read(string file, Realm? db, Dictionary<string, string> result, OsuActiveSkin? active,
        CancellationToken token)
    {
        if (db != null)
        {
            foreach (var skin in OsuActiveSkin.Lazer(file, db, token))
                result[skin.Id] = skin.Revision;
            return;
        }
        var root = StableRoot(file);
        if (!root.Exists || root.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline };
        foreach (var item in root.EnumerateFileSystemInfos("*", options))
        {
            token.ThrowIfCancellationRequested();
            if (item is FileInfo archive)
            {
                if (archive.Extension.Equals(".osk", StringComparison.OrdinalIgnoreCase) ||
                    archive.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                    result[item.Name] = $"{archive.Length}/{archive.LastWriteTimeUtc.Ticks}";
                continue;
            }
            if (item is not DirectoryInfo folder) continue;
            try
            {
                result[item.Name] = active?.Path == item.FullName ? active.Revision :
                    OsuActiveSkin.Stable(folder, token).Revision;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // Let the per-item installer report it without hiding healthy siblings.
                result[item.Name] = "unreadable";
            }
        }
    }

    public static IEnumerable<(string Path, string? Preset)> Targets(string file, string[] entries)
    {
        bool lazer = LibraryPaths.IsLazerDatabase(file);
        var root = StableRoot(file);
        foreach (var id in entries)
        {
            if (lazer)
            {
                if (Guid.TryParseExact(id, "N", out _)) yield return (file, id);
                continue;
            }
            if (string.IsNullOrWhiteSpace(id) || id.EndsWith('.') || id.Contains(':') || id != Path.GetFileName(id)
                || !root.Exists || root.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            string target = Path.Combine(root.FullName, id);
            if ((File.Exists(target) || Directory.Exists(target)) &&
                !File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint)) yield return (target, null);
        }
    }
}
