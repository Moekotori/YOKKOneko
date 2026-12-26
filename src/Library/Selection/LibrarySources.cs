using System.Text.Json;

namespace YokkoNeko.Library.Selection;

// Paths stay in the local device profile. A missing drive is not a request to remove it.
public sealed record LibrarySources(string[] Roots, string Active, string? Focus = null)
{
    public const string All = "@all";
    public const string BuiltIn = "@builtin";
    public const int Limit = 32;
    internal static readonly StringComparer Paths = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly LibrarySources Empty = new([], BuiltIn);

    public static LibrarySources Read(string directory)
    {
        string file = Path.Combine(directory, "sources.json");
        try
        {
            if (new FileInfo(file) is not { Exists: true, Length: > 0 and < 1048576 }) return Empty;
            var data = JsonSerializer.Deserialize<LibrarySources>(File.ReadAllBytes(file));
            if (data?.Roots is not { Length: <= Limit } || data.Roots.Any(p => string.IsNullOrWhiteSpace(p)
                    || !Path.IsPathFullyQualified(p))) return Empty;
            return data.Active is All or BuiltIn || data.Roots.Contains(data.Active, Paths) ? data : Empty;
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is JsonException) { return Empty; }
    }

    public LibrarySources Select(string path, bool combine = false)
    {
        if (path == BuiltIn || path == All)
            return this with { Active = path == All && Roots.Length == 0 ? BuiltIn : path };
        return TrySelectPath(path, combine, out _) ??
            throw new InvalidOperationException($"曲库已添加 {Limit} 个来源，请先移除不用的来源");
    }

    internal LibrarySources? TrySelectPath(string path, bool combine, out string root)
    {
        string normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var existing = Array.Find(Roots, source => Paths.Equals(source, normalized)) ??
            OsuLibraryLocations.ExistingRoot(Roots, normalized);
        root = existing ?? normalized;
        if (existing != null) return this with { Active = combine ? All : existing };
        if (Roots.Length >= Limit) return null;
        return new([..Roots, root], combine ? All : root, Focus);
    }

    public LibrarySources MountOsu(IEnumerable<string> paths, CancellationToken token = default)
    {
        var state = this;
        bool found = false;
        foreach (string path in paths)
        {
            token.ThrowIfCancellationRequested();
            if (OsuLibraryLocations.Describe(path) is not { } item) continue;
            state = state.Select(item.Path, combine: true);
            found = true;
        }
        return found ? state : throw new DirectoryNotFoundException();
    }

    public LibrarySources Remove(int index)
    {
        if ((uint)index >= Roots.Length) return this;
        var remaining = Roots.Where((_, i) => i != index).ToArray();
        return new(remaining, remaining.Length == 0 ? BuiltIn : Paths.Equals(Active, Roots[index]) ? All : Active, Focus);
    }

    public void Save(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "sources.json");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this));
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
