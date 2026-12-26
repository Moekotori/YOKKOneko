using System.Security.Cryptography;

namespace YokkoNeko.Updates;

public sealed record Block(string Sha256, int Size, long Offset, int Packed);
public sealed record GameFile(string Path, string Sha256, Block[] Blocks);
public sealed record ReleaseManifest(int Schema, string Version, string Notes, string PackSha256, GameFile[] Files)
{
    public const string Name = "windows.json";
    public const string Game = "YOKKO Neko.exe";
    public const string Resources = "YOKKO Neko.pck";
    public const string Installer = "NekoUpdate.exe";
    public const string Data = "data_YokkoNeko_windows_x86_64/";
    public const int MaxBytes = 8 * 1024 * 1024;

    public static Version ParseVersion(string value)
    {
        if (!System.Version.TryParse(value, out var v) || v.Build < 0 || v.Revision >= 0 || v.ToString() != value)
            throw new InvalidDataException("Use a numeric major.minor.patch version.");
        return v;
    }

    public static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    public static bool Matches(string path, string digest)
    {
        if (!File.Exists(path)) return false;
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)) == digest;
    }

    public void Validate()
    {
        ParseVersion(Version);
        if (Schema != 1 || Notes.Length > 4096 || Files.Length > 10000 || !Digest(PackSha256))
            throw new InvalidDataException("Unsupported release.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long offset = 0;
        foreach (var file in Files)
        {
            if (!Allowed(file.Path) || !paths.Add(file.Path) || !Digest(file.Sha256))
                throw new InvalidDataException("Invalid release path or hash.");
            foreach (var block in file.Blocks)
            {
                if (block.Offset != offset || block.Packed is <= 0 or > 2097152 ||
                    block.Size is <= 0 or > 1048576 || !Digest(block.Sha256))
                    throw new InvalidDataException("Invalid block.");
                offset += block.Packed;
            }
        }
        if (offset >= 2147483648L || !paths.IsSupersetOf([Game, Resources, Installer, Data + "YokkoNeko.dll"]))
            throw new InvalidDataException("Incomplete or oversized release.");
    }

    private static bool Digest(string hash) => hash.Length == 64 && hash.All(char.IsAsciiHexDigitUpper);

    private static bool Allowed(string name)
    {
        if (name is Game or Resources or Installer) return true;
        return name.StartsWith(Data, StringComparison.Ordinal) && name[Data.Length..].Split('/').All(part =>
            part.Length > 0 && !part.EndsWith('.') && !part.EndsWith(' ') &&
            part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !part.Contains('\\') && !part.Contains(':'));
    }
}
