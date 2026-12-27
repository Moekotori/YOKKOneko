using System.Text.Json;
using static YokkoNeko.Online.Downloads.StepManiaCatalog;

namespace YokkoNeko.Online.Downloads;

// The directory's JSON table (unlike its CSV) includes banner paths. Sort by date to
// locate nearby rows, but always join by pack ID: filtering and upload order can differ.
internal static class StepManiaBanners
{
    public static Uri Index(int first, string term)
    {
        int start = term.Length == 0 ? Math.Max(0, first - 32) : 0;
        string search = term.Length == 0 ? "" : "&search%5Bvalue%5D=" + Uri.EscapeDataString(term);
        return new($"{Site}/api/packs/datatables?draw=1&start={start}&length=200" +
            "&order%5B0%5D%5Bcolumn%5D=5&order%5B0%5D%5Bdir%5D=desc" + search);
    }

    public static Dictionary<Uri, Uri> Read(JsonElement root)
    {
        Dictionary<Uri, Uri> result = [];
        foreach (var row in root.Field("data").Rows().Take(200))
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 2) continue;
            string? key = Attribute(row[1], "href=\"/pack/");
            if (key == null || ChartLinks.Positive(key.TrimEnd('/')) is not int id) continue;
            string? file = Attribute(row[0], "src=\"/media/images/packs/");
            if (file == null || Path.GetExtension(file) is not (".png" or ".jpg" or ".webp")) continue;
            var stem = Path.GetFileNameWithoutExtension(file);
            if (stem.Length != 40 || file.Length != stem.Length + Path.GetExtension(file).Length ||
                !stem.All(char.IsAsciiHexDigit)) continue;
            result[new($"{Site}/pack/{id}")] = new($"{Site}/media/images/packs/{file}");
        }
        return result;
    }

    private static string? Attribute(JsonElement cell, string prefix)
    {
        if (cell.ValueKind != JsonValueKind.String) return null;
        var text = cell.GetString()!;
        int start = text.IndexOf(prefix, StringComparison.Ordinal);
        if (start < 0) return null;
        start += prefix.Length;
        int end = text.IndexOf('"', start);
        return end > start ? text[start..end] : null;
    }
}
