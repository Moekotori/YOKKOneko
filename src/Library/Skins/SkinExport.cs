using System.IO.Compression;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// A failed conversion must never truncate the destination selected in the save dialog.
internal static class SkinExport
{
    public static void Write(ISkinConverter converter, SkinInfo info, PreparedSkin skin, SkinLayout layout,
        ZipArchive? package, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is not (".osk" or ".qs" or ".zip" or ".msz" or ".msp"))
            throw new InvalidDataException("issue.skin.export_format");
        if (skin.Mode.InterfaceOnly || skin.Mode.Lanes.All(lane => lane.Tap == null && lane.Head == null))
            throw new InvalidDataException("issue.skin.export_notes");
        if (skin.Bms != null || info.DeckKeys > 0 || skin.Mode.Keys is not (4 or 7))
            throw new InvalidDataException("issue.skin.layout");

        var sounds = package == null || extension is ".msp" or ".zip" ? new Dictionary<string, byte[]>()
            : SkinSounds.Read(package, token).ToDictionary(sound => sound.Name, sound => sound.Data);
        string target = Path.GetFullPath(path);
        string temp = Path.Combine(Path.GetDirectoryName(target)!, $".yokko-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long left = 160L << 20;
                void WriteEntry(string name, byte[] data)
                {
                    token.ThrowIfCancellationRequested();
                    if (name.Length > 768 || name.Contains('\\') || name.Contains(':') ||
                        name.Split('/').Any(part => part is "" or "." or ".." || part.Any(char.IsControl)) ||
                        !names.Add(name)) throw new InvalidDataException("issue.skin.path");
                    if (names.Count > 8192 || (left -= data.Length) < 0)
                        throw new InvalidDataException("issue.skin.resource_size");
                    using var output = zip.CreateEntry(name, CompressionLevel.Fastest).Open();
                    output.Write(data);
                }

                converter.Convert(info, skin, layout, sounds, extension, WriteEntry, token);
                if (names.Count == 0) throw new InvalidDataException("issue.skin.export_notes");
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, target, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
