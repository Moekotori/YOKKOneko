using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Replays;

// Accept only immutable copies in this profile or a local score recording.
public sealed class ArchiveTransfer(string profile)
{
    private readonly string root = Path.GetFullPath(profile);

    public ReplayRecording Read(string file)
    {
        file = Path.GetFullPath(file);
        string? directory = Path.GetDirectoryName(file);
        string key = Path.GetFileNameWithoutExtension(file);
        bool local = LibrarySources.Paths.Equals(directory, Path.Combine(root, "replays")) &&
            file.EndsWith(".ynr", StringComparison.OrdinalIgnoreCase) && Guid.TryParseExact(key, "N", out _);
        bool imported = LibrarySources.Paths.Equals(directory, Path.Combine(root, "imported-replays")) &&
            key.Length == 64 && key.All(char.IsAsciiHexDigit) && ReplayReader.Supports(file);
        if ((!local && !imported) || File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("issue.replay.id");
        using var stream = File.OpenRead(file);
        return ReplayReader.Decode(stream, file);
    }

    public string Export(string file, string destination)
    {
        Read(file);
        Directory.CreateDirectory(destination);
        var target = Path.Combine(destination, "YOKKO-" + Path.GetFileName(file));
        if (File.Exists(target)) target = Path.Combine(destination, $"YOKKO-{Guid.NewGuid():N}" + Path.GetExtension(file));
        File.Copy(file, target);
        return target;
    }
}
