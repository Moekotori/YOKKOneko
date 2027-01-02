using YokkoNeko.Core;
using System.Text.Json;

namespace YokkoNeko.Library.Selection;

// Paths stay in the local device profile. A missing drive is not a request to remove it.
public sealed record LibrarySources(string[] Roots, string Active, string? Focus = null)
{
    public const string All = "@all";
    public const string BuiltIn = "@builtin";
    public const string ReturnToLibrary = "@return";
    public string? PreviousSource { get; init; }
    public string? PreviousFocus { get; init; }
    public const int Limit = 32;
    internal static readonly StringComparer Paths = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly LibrarySources Empty = new([], BuiltIn);
    private static readonly object WriteGate = new();

    // A single source is a temporary browsing choice. Keep the difficulty when returning to Play.
    public bool IsDefaultView() => Roots.Length == 0 || Active == All;
    public LibrarySources DefaultView() => IsDefaultView()
        ? this : new(Roots, All, Active == BuiltIn ? PreviousFocus : Focus);

    public static LibrarySources Read(string directory)
    {
        try { return ReadForUpdate(directory); }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is JsonException) { return Empty; }
    }

    // Registration must never replace an unreadable profile with an empty list of sources.
    internal static LibrarySources ReadForUpdate(string directory)
    {
        string file = Path.Combine(directory, "sources.json");
        if (!File.Exists(file)) return Empty;
        if (new FileInfo(file).Length is <= 0 or >= 1048576) throw new InvalidDataException("issue.library.sources");
        var data = JsonSerializer.Deserialize<LibrarySources>(File.ReadAllBytes(file));
        if (data?.Roots is not { Length: <= Limit } || data.Roots.Any(p => string.IsNullOrWhiteSpace(p)
                || !Path.IsPathFullyQualified(p)) ||
            data.Active is not (All or BuiltIn) && !data.Roots.Contains(data.Active, Paths))
            throw new InvalidDataException("issue.library.sources");
        return data;
    }

    internal static bool Register(string directory, string path, string identity)
    {
        lock (WriteGate)
        {
            var state = ReadForUpdate(directory);
            var selected = state.TrySelectPath(path, false, out _);
            if (selected == null) return false;
            var imported = selected.WithImportedChart(identity);
            if (state != imported) imported.Write(directory);
            return true;
        }
    }

    // Focus the imported difficulty alongside the other mounted sources.
    public LibrarySources WithImportedChart(string identity) =>
        this with { Active = Roots.Length > 1 ? All : Active, Focus = identity };

    public LibrarySources Select(string path, bool combine = false)
    {
        if (path == BuiltIn)
            return Active == BuiltIn ? this : new(Roots, BuiltIn) { PreviousSource = Active, PreviousFocus = Focus };
        if (path == ReturnToLibrary)
        {
            if (Active != BuiltIn || Roots.Length == 0) return this;
            // Older profiles and removed mounts have no usable return path.
            var previous = Array.Find(Roots, root => Paths.Equals(root, PreviousSource));
            return new(Roots, previous ?? All, PreviousFocus);
        }
        if (path == All)
            return Roots.Length == 0 ? this : new(Roots, All, Focus);
        return TrySelectPath(path, combine, out _) ??
            throw new InvalidOperationException(Issue.With("issue.library.limit", $"{Limit}"));
    }

    internal LibrarySources? TrySelectPath(string path, bool combine, out string root)
    {
        string normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!Directory.Exists(normalized)) normalized = ArchiveVolumes.Primary(normalized);
        var existing = Array.Find(Roots, source => Paths.Equals(source, normalized)) ??
            OsuLibraryLocations.ExistingRoot(Roots, normalized);
        root = existing ?? normalized;
        if (existing != null) return new(Roots, combine ? All : existing, Focus);
        if (Roots.Length >= Limit) return null;
        return new([..Roots, root], combine ? All : root, Focus);
    }

    public LibrarySources MountOsu(IEnumerable<string> paths, CancellationToken token = default)
        => MountLibraries(paths, token, osuOnly: true);

    public LibrarySources MountLibraries(IEnumerable<string> paths, CancellationToken token = default, bool osuOnly = false)
    {
        var state = this;
        bool found = false;
        foreach (string path in paths)
        {
            token.ThrowIfCancellationRequested();
            var client = OsuLibraryLocations.Describe(path);
            if (client == null && (osuOnly || !Path.IsPathFullyQualified(path) || !Directory.Exists(path) ||
                Path.GetDirectoryName(path) == null)) continue;
            state = state.Select(client?.Path ?? path, combine: true);
            found = true;
        }
        return found ? state : throw new DirectoryNotFoundException("issue.system.folder");
    }

    public LibrarySources Remove(int index)
    {
        if ((uint)index >= Roots.Length) return this;
        var remaining = Roots.Where((_, i) => i != index).ToArray();
        if (remaining.Length == 0) return new(remaining, BuiltIn, Focus);
        if (Paths.Equals(PreviousSource, Roots[index])) return new(remaining, Active, Focus);
        return this with { Roots = remaining, Active = Paths.Equals(Active, Roots[index]) ? All : Active };
    }

    public void Save(string directory)
    {
        lock (WriteGate) Write(directory);
    }

    private void Write(string directory)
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
