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

    public string Export(string file, string destination, string format = "", IndexedChart? chart = null)
    {
        var recording = Read(file);
        string extension = Path.GetExtension(file);
        if (format is not ("" or "ynr" or "osr" or "qr" or "mr" or "ettr"))
            throw new InvalidDataException("issue.replay.format");
        bool etterna = format == "ettr";
        bool convert = format != "" && (etterna ? recording.EtternaFileName == null :
            !extension.Equals("." + format, StringComparison.OrdinalIgnoreCase));
        if (convert) extension = "." + format;
        Directory.CreateDirectory(destination);
        string target;
        if (etterna)
        {
            // The score key must match the basename even when exporting a second copy.
            string name = recording.EtternaFileName ?? EtternaExport.NewFileName();
            target = Path.Combine(destination, name);
            if (File.Exists(target))
                target = Path.Combine(Directory.CreateDirectory(Path.Combine(destination, $"YOKKO-{Guid.NewGuid():N}")).FullName, name);
        }
        else
        {
            target = Path.Combine(destination, $"YOKKO-{Path.GetFileNameWithoutExtension(file)}{extension}");
            if (File.Exists(target)) target = Path.Combine(destination, $"YOKKO-{Guid.NewGuid():N}{extension}");
        }
        if (!convert)
        {
            File.Copy(file, target);
            return target;
        }

        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                ReplayConversion.Write(output, recording, chart ?? throw new InvalidDataException("issue.replay.chart"),
                    format, Path.GetFileName(target));
            File.Move(temporary, target);
            return target;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
