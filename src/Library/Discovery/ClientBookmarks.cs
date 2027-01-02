using System.Text.Json;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Discovery;

// Remember portable installations separately from the user's mounted song directories.
internal static class ClientBookmarks
{
    private const string FileName = "client-folders.json";

    internal static string[] Read(string profile)
    {
        try
        {
            var path = Path.Combine(profile, FileName);
            if (new FileInfo(path) is { Exists: true, Length: > 0 and <= 262144 })
                return (JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(path)) ?? [])
                    .Where(s => !string.IsNullOrWhiteSpace(s) && ClientInstallations.Local(s)).Take(32).ToArray();
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is JsonException) { }
        return [];
    }

    internal static void Remember(string profile, string path)
    {
        try
        {
            var previous = Read(profile);
            if (previous.Contains(path, LibrarySources.Paths)) return;
            Directory.CreateDirectory(profile);
            var file = Path.Combine(profile, FileName);
            File.WriteAllBytes(file + ".tmp", JsonSerializer.SerializeToUtf8Bytes(previous.Prepend(path).Take(32).ToArray()));
            File.Move(file + ".tmp", file, true);
        }
        catch (Exception e) when (ScanBuilder.FileError(e)) { }
    }
}
