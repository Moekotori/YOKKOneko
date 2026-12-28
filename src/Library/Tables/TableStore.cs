using System.Text.Json;
using YokkoNeko.Import.Tables;

namespace YokkoNeko.Library.Tables;

public sealed class TableStore(string directory,
    Func<int, CancellationToken, Task<(byte[] Header, byte[] Data)>> fetch)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    internal static string LocalPath(string root) => Path.Combine(root, "table-0.json");

    internal static Core.Dans.BmsCourse[] LocalCourses(string path, CancellationToken token)
    {
        // A malformed optional table must not prevent opening other courses.
        try { return BmsTableReader.Read(Read(path), "BMS", token).Courses; }
        catch (Exception e) when (e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        { return []; }
    }

    // One slot per built-in table and one for the most recently imported file.
    public async Task<TableMatches> Open(int source, string path, bool refresh, IndexedChart[] charts, CancellationToken token)
    {
        if (source is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(source), "issue.table.source");
        string cache = source == 0 ? LocalPath(directory) : Path.Combine(directory, $"table-{source}.json");
        BmsTable table;
        bool save = true;
        if (source == 0 && path != "")
        {
            var bytes = Read(path);
            var file = BmsTableReader.DataFile(bytes, token);
            var name = Path.GetFileNameWithoutExtension(path);
            if (file.StartsWith("./", StringComparison.Ordinal)) file = file[2..];
            if (file == "") table = BmsTableReader.Read(bytes, name, token);
            else
            {
                // A local header may refer to its sibling data JSON, never a URL or another directory.
                if (file.IndexOfAny(['/', '\\', ':']) >= 0 || !file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("issue.table.sibling");
                var sibling = Path.Combine(Path.GetDirectoryName(path)!, file);
                if ((File.GetAttributes(sibling) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("issue.table.sibling");
                table = BmsTableReader.Read(Read(sibling), name, token, bytes);
            }
        }
        else if (source == 0 || !refresh && File.Exists(cache))
        {
            table = BmsTableReader.Read(Read(cache), "BMS", token);
            save = false;
        }
        else
        {
            var (header, data) = await fetch(source, token).ConfigureAwait(false);
            table = BmsTableReader.Read(data, "BMS", token, header);
        }
        var result = TableMatches.Match(table, charts, token);
        if (save)
        {
            token.ThrowIfCancellationRequested();
            Directory.CreateDirectory(directory);
            var temp = cache + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await using (var output = File.Create(temp))
                {
                    await JsonSerializer.SerializeAsync(output, table, Options, token);
                    if (output.Length > BmsTableReader.Limit) throw new InvalidDataException("issue.table.size");
                }
                token.ThrowIfCancellationRequested();
                File.Move(temp, cache, true);
            }
            finally { File.Delete(temp); }
        }
        return result;
    }

    private static byte[] Read(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length is 0 or > BmsTableReader.Limit) throw new InvalidDataException("issue.table.size");
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }
}
