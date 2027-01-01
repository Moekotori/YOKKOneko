using System.IO.Compression;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Dans;

namespace YokkoNeko.Import.Tables;

public sealed record BmsTable(string Name, BmsLevel[] Folders)
{
    public BmsCourse[] Courses { get; init; } = [];
}
public sealed record BmsLevel(string Name, BmsEntry[] Songs);
public sealed record BmsEntry(string Title, string Artist, string Md5, string Sha256);

public static class BmsTableReader
{
    public const int Limit = 16 << 20;
    private const int RowLimit = 50000;
    private const int LevelLimit = 512;

    // Local .bmt files use folders. Published tables pair a header with a flat data array.
    public static BmsTable Read(byte[] data, string fallback, CancellationToken token, byte[]? header = null)
    {
        using var body = Document(data, token);
        using var description = header == null ? null : Document(header, token);
        var root = body.RootElement;
        var info = description?.RootElement ?? root;
        string title = Text(info, "name");
        string prefix = Text(info, "symbol");
        if (prefix == "") prefix = Text(info, "tag");
        var order = new Dictionary<string, int>();
        var groups = new Dictionary<string, List<BmsEntry>>();
        int count = 0;

        void Add(string level, JsonElement row)
        {
            token.ThrowIfCancellationRequested();
            if (++count > RowLimit)
                throw new InvalidDataException(Issue.With("issue.table.entries", $"{RowLimit}"));
            var md5 = Digest(row, "md5", 32);
            var sha = Digest(row, "sha256", 64);
            if (md5 == "" && sha == "") return;
            if (level == "") level = "?";
            if (!groups.TryGetValue(level, out var songs))
            {
                if (groups.Count >= LevelLimit)
                    throw new InvalidDataException(Issue.With("issue.table.levels", $"{LevelLimit}"));
                groups.Add(level, songs = []);
            }
            string name = Text(row, "title");
            songs.Add(new(name.Length > 0 ? name : (sha + md5)[..12], Text(row, "artist"), md5, sha));
        }

        if (root.ValueKind == JsonValueKind.Object && ArrayOf(root, "folder", "folders") is { } folders)
        {
            foreach (var folder in folders.EnumerateArray())
            {
                string level = Text(folder, "name");
                if (ArrayOf(folder, "song", "songs") is not { } rows) continue;
                foreach (var row in rows.EnumerateArray()) Add(level, row);
            }
            prefix = "";
        }
        else
        {
            var rows = root.ValueKind == JsonValueKind.Array ? root : ArrayOf(root, "data", "songs");
            if (rows == null && ArrayOf(info, "course", "courses") == null)
                throw new InvalidDataException("issue.table.rows");
            if (info.ValueKind == JsonValueKind.Object && info.TryGetProperty("level_order", out var levels)
                && levels.ValueKind == JsonValueKind.Array)
                foreach (var level in levels.EnumerateArray())
                {
                    if (order.Count >= LevelLimit)
                        throw new InvalidDataException(Issue.With("issue.table.levels", $"{LevelLimit}"));
                    order.TryAdd(Value(level), order.Count);
                }
            if (rows.HasValue)
                foreach (var row in rows.Value.EnumerateArray()) Add(Text(row, "level"), row);
        }
        string name = title.Length > 0 ? title : fallback;
        var courses = TableCourses.Read(info, name, groups.Values.SelectMany(g => g), token);
        if (groups.Count == 0 && courses.Length == 0) throw new InvalidDataException("issue.table.empty");
        if (groups.Count == 0)
        {
            var foldersByCourse = courses.Select(c => new BmsLevel(c.Rank, c.Songs.Select(s =>
                new BmsEntry(s.Title, s.Artist, s.Hash.Length == 32 ? s.Hash : "",
                    s.Hash.Length == 64 ? s.Hash : "")).ToArray())).ToArray();
            return new(name, foldersByCourse) { Courses = courses };
        }
        IEnumerable<string> keys = groups.Keys;
        if (order.Count != 0 || root.ValueKind == JsonValueKind.Array || root.TryGetProperty("data", out _))
            keys = keys.OrderBy(k => order.GetValueOrDefault(k, int.MaxValue))
                .ThenBy(k => int.TryParse(k, out var n) ? n : int.MaxValue);
        return new(name, keys.Select(k =>
            new BmsLevel(k.StartsWith(prefix, StringComparison.Ordinal) ? k : prefix + k, groups[k].ToArray())).ToArray())
            { Courses = courses };
    }

    public static string DataFile(byte[] bytes, CancellationToken token)
    {
        using var doc = Document(bytes, token);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || ArrayOf(root, "folder", "folders") != null ||
            ArrayOf(root, "data", "songs") != null) return "";
        return Text(root, "data_url");
    }

    private static JsonDocument Document(byte[] input, CancellationToken token)
    {
        if (input.Length is 0 or > Limit) throw new InvalidDataException("issue.table.size");
        if (input.Length > 1 && input[0] == 31 && input[1] == 139)
        {
            using var gzip = new GZipStream(new MemoryStream(input), CompressionMode.Decompress);
            using var raw = new MemoryStream();
            byte[] chunk = new byte[32768];
            int n;
            while ((n = gzip.Read(chunk)) > 0)
            {
                token.ThrowIfCancellationRequested();
                if (raw.Length + n > Limit) throw new InvalidDataException("issue.table.size");
                raw.Write(chunk, 0, n);
            }
            input = raw.ToArray();
        }
        int skip = input.AsSpan().StartsWith("\uFEFF"u8) ? 3 : 0;
        return JsonDocument.Parse(input.AsMemory(skip), new() { MaxDepth = 24 });
    }

    internal static JsonElement? ArrayOf(JsonElement row, string first, string second) =>
        row.ValueKind == JsonValueKind.Object && (row.TryGetProperty(first, out var a) || row.TryGetProperty(second, out a))
            && a.ValueKind == JsonValueKind.Array ? a : null;

    private static string Digest(JsonElement row, string key, int length)
    {
        string value = Text(row, key);
        return value.Length == length && value.All(Uri.IsHexDigit) ? value.ToUpperInvariant() : "";
    }

    internal static string Text(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var x) ? Value(x) : "";

    internal static string Value(JsonElement x)
    {
        string text = x.ValueKind switch
        {
            JsonValueKind.String => x.GetString()!.Trim(),
            JsonValueKind.Number => x.GetRawText(),
            _ => ""
        };
        if (text.Length > 1024) throw new InvalidDataException("issue.table.text");
        return text.Replace('\n', ' ').Replace('\r', ' ');
    }
}
