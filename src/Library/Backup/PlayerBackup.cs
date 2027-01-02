using System.Globalization;
using System.IO.Compression;

namespace YokkoNeko.Library.Backup;

// Only player-owned data. Never crawl the mounted library, downloads, external
// replays, network preferences or rebuildable caches.
public static class PlayerBackup
{
    private static readonly string[] files =
    [
        "player-name.cfg", "player-avatar.png", "shortcuts.cfg", "judgement.cfg", "play-tuning.cfg",
        "play-visuals.cfg", "mania-scroll.cfg", "mania-mods.cfg", "mania-presets.cfg", "hud-layout.cfg",
        "result-layout.cfg", "audio.cfg", "display.cfg", "language.cfg", "home.cfg", "skins/selection.json",
        "song-select/shelves.json", "song-select/shelves.json.bak", "song-select/scores.jsonl"
    ];

    public static void Create(string root, DateOnly day, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string folder = Path.Combine(root, "backups");
        Directory.CreateDirectory(folder);
        using var guard = new FileStream(Path.Combine(folder, "backup.lock"), FileMode.OpenOrCreate,
            FileAccess.Write, FileShare.None);
        var buffer = new byte[65536];
        SaveProfile(root, folder, day, buffer, token);
        // Local takes and HUD pictures have immutable names. Keep a single
        // additional copy across all dates, including after a source disappears.
        Mirror(root, folder, "song-select/replays", "*.ynr", buffer, token);
        Mirror(root, folder, "hud-pictures", "*.png", buffer, token);
    }

    private static void SaveProfile(string root, string folder, DateOnly day, byte[] buffer, CancellationToken token)
    {
        string daily = Path.Combine(folder, "profile-" + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".zip");
        string temp = Path.Combine(folder, "profile.zip.tmp");
        try
        {
            int count = 0;
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
                {
                    foreach (string name in files.Concat(Entries(root, "song-select/attempts", "*.json")))
                    {
                        token.ThrowIfCancellationRequested();
                        using var source = Open(Path.Combine(root, name));
                        if (source == null) continue;
                        using var entry = zip.CreateEntry(name, CompressionLevel.Fastest).Open();
                        Copy(source, entry, buffer, token);
                        count++;
                    }
                }
                if (count == 0) return;
                output.Flush(true);
            }
            token.ThrowIfCancellationRequested();
            // Keep the first snapshot of each day even if the profile is reset later.
            string latest = Path.Combine(folder, "latest.zip");
            File.Move(temp, latest, overwrite: true);
            if (!File.Exists(daily))
            {
                using (var source = File.OpenRead(latest))
                using (var copy = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    Copy(source, copy, buffer, token);
                token.ThrowIfCancellationRequested();
                File.Move(temp, daily);
            }
            foreach (var old in Directory.EnumerateFiles(folder, "profile-????????.zip")
                .Where(p => DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(p).AsSpan(8),
                    "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                .OrderDescending(StringComparer.Ordinal).Skip(3))
                File.Delete(old);
        }
        finally { File.Delete(temp); }
    }

    private static IEnumerable<string> Entries(string root, string relative, string pattern)
    {
        string folder = Path.Combine(root, relative);
        if (!Directory.Exists(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) yield break;
        foreach (string path in Directory.EnumerateFiles(folder, pattern))
            yield return relative + "/" + Path.GetFileName(path);
    }

    private static FileStream? Open(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return null;
            return new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static void Mirror(string root, string folder, string relative, string pattern, byte[] buffer, CancellationToken token)
    {
        foreach (string name in Entries(root, relative, pattern))
        {
            token.ThrowIfCancellationRequested();
            string target = Path.Combine(folder, name);
            if (File.Exists(target)) continue;
            using var source = Open(Path.Combine(root, name));
            if (source == null) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string tmp = target + ".tmp";
            try
            {
                using (var output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    Copy(source, output, buffer, token);
                File.Move(tmp, target);
            }
            finally { File.Delete(tmp); }
        }
    }

    private static void Copy(FileStream source, Stream output, byte[] buffer, CancellationToken token)
    {
        long remaining = source.Length;
        while (remaining > 0)
        {
            token.ThrowIfCancellationRequested();
            int n = source.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
            if (n == 0) throw new EndOfStreamException();
            output.Write(buffer, 0, n);
            remaining -= n;
        }
    }
}
