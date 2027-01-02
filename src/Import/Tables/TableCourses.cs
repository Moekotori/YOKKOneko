using System.Text.Json;
using YokkoNeko.Core.Dans;
using static YokkoNeko.Import.Tables.BmsTableReader;

namespace YokkoNeko.Import.Tables;

// GLAssist headers group courses by edition. beatoraja caches may instead put
// the songs directly on each course. Never follow URLs supplied by a table.
internal static class TableCourses
{
    public static BmsCourse[] Read(JsonElement info, string name, IEnumerable<BmsEntry> entries, CancellationToken token)
    {
        if (ArrayOf(info, "course", "courses") is not { } groups) return [];
        var metadata = new Dictionary<string, BmsEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (entry.Md5 != "") metadata.TryAdd(entry.Md5, entry);
            if (entry.Sha256 != "") metadata.TryAdd(entry.Sha256, entry);
        }
        List<BmsCourse> courses = [];
        string series = $"BMS · {name}";
        foreach (var group in groups.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            if (group.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in group.EnumerateArray()) Add(row);
            }
            else Add(group);
        }
        return courses.ToArray();

        void Add(JsonElement row)
        {
            token.ThrowIfCancellationRequested();
            if (courses.Count >= 256 || row.ValueKind != JsonValueKind.Object) return;
            string rank = Text(row, "name");
            if (rank == "") rank = Text(row, "rank");
            var rows = ArrayOf(row, "md5", "sha256") ?? ArrayOf(row, "song", "songs") ??
                ArrayOf(row, "chart", "charts") ?? ArrayOf(row, "hash", "hashes");
            if (rank == "" || rows == null || rows.Value.GetArrayLength() is < 2 or > 12) return;
            bool mirror = !row.TryGetProperty("mirror", out var option) || option.ValueKind != JsonValueKind.False;
            if (ArrayOf(row, "constraint", "constraints") is { } constraints)
            {
                foreach (var item in constraints.EnumerateArray())
                {
                    switch (Value(item).ToLowerInvariant())
                    {
                        case "grade": case "class": mirror = false; break;
                        case "grade_mirror": case "grade_random": case "gauge_lr2": case "ln": break;
                        default: return; // Do not label a no-GOOD or no-speed variant as a normal clear.
                    }
                }
            }
            List<BmsCourseSong> songs = [];
            foreach (var item in rows.Value.EnumerateArray())
            {
                string hash = Value(item);
                if (hash == "") hash = Text(item, "hash");
                if (hash == "") hash = Text(item, "md5");
                if (hash == "") hash = Text(item, "sha256");
                if (hash.Length is not (32 or 64) || !hash.All(Uri.IsHexDigit)) return;
                string title = Text(item, "title");
                if (Text(item, "subtitle") is { Length: > 0 } subtitle && !title.EndsWith(subtitle, StringComparison.Ordinal))
                    title = (title + " " + subtitle).Trim();
                string artist = Text(item, "artist");
                metadata.TryGetValue(hash, out var entry);
                songs.Add(new(title.Length != 0 ? title : entry?.Title ?? hash[..12], hash.ToLowerInvariant(),
                    Artist: artist.Length != 0 ? artist : entry?.Artist ?? ""));
            }
            int keys = int.TryParse(Text(row, "keys"), out var k) && k is 4 or 5 or 7 or 9 or 10 or 14 ? k : 0;
            courses.Add(new(series, rank, songs.ToArray(), keys, mirror));
        }
    }
}
