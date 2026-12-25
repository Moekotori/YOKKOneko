using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace YokkoNeko.Library.Selection;

// Paths stay in the local device profile. A missing drive is not a request to remove it.
public sealed record LibrarySources(string[] Roots, string Active, string? Focus = null)
{
    public const string All = "@all";
    public const string BuiltIn = "@builtin";
    private const int Limit = 32;
    private static readonly StringComparer Paths = OperatingSystem.IsWindows()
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
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!Roots.Contains(root, Paths) && Roots.Length >= Limit)
            throw new InvalidOperationException($"曲库已添加 {Limit} 个来源，请先移除不用的来源");
        string[] roots = Roots.Contains(root, Paths) ? Roots : Roots.Append(root).ToArray();
        return new(roots, combine ? All : root, Focus);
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

// Only seed the parser. The scanner still checks path, size and mtime and resolves all assets again.
// Realm and stable summaries must come from the current database.
internal static class SongIndexCache
{
    private const int MaxRows = 100000;
    private const int MaxBytes = 96 * 1024 * 1024;
    private static string Location(string directory, string root) => Path.Combine(directory, "index",
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root))) + ".v1.jsonl");

    public static ScanResult? Read(string directory, string root, CancellationToken token)
    {
        try
        {
            string path = Location(directory, root);
            if (new FileInfo(path) is not { Exists: true, Length: > 0 and <= MaxBytes }) return null;
            var rows = new List<IndexedChart>();
            foreach (string line in File.ReadLines(path))
            {
                token.ThrowIfCancellationRequested();
                if (line.Length > 1048576 || rows.Count >= MaxRows) return null;
                var row = JsonSerializer.Deserialize<IndexedChart>(line);
                if (row is not { File.Path.Length: > 0, Metadata.Title: not null, Metadata.Artist: not null,
                    Metadata.Difficulty: not null, Metadata.Creator: not null, Sha256.Length: 64 }
                    || row.Metadata.DifficultyIndex < 0 || row.Source == ChartSource.Lazer) return null;
                rows.Add(row);
            }
            return new(rows, [], default, true);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is JsonException) { return null; }
    }

    public static void Save(string directory, string root, ScanResult result, CancellationToken token)
    {
        if (!result.IsComplete || result.LazerDatabase != null || result.Progress.Reused == result.Charts.Count) return;
        var path = Location(directory, root);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var errors = result.Issues.Select(i => i.File).ToHashSet();
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536))
            {
                int rows = 0;
                foreach (var chart in result.Charts)
                {
                    token.ThrowIfCancellationRequested();
                    if (chart.Sha256 == null || chart.Metadata.Osu?.Stable != null || errors.Contains(chart.File)) continue;
                    var row = JsonSerializer.SerializeToUtf8Bytes(chart);
                    if (row.Length > 1048576) continue;
                    if (output.Position + row.Length + 1 > MaxBytes || rows++ >= MaxRows) break;
                    output.Write(row);
                    output.WriteByte(10);
                }
            }
            File.Move(temp, path, true);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is JsonException) { /* A cache miss is recoverable. */ }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
    }
}
