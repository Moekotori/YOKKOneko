using System.IO.Enumeration;
using System.Text;
using System.Text.Json;

namespace YokkoNeko.Import.Skins;

// LR2's virtual theme root and relative includes may only name indexed entries.
// References are resolved by the archive index, never by a direct open.
internal sealed class BmsSkinFiles(SkinSource source)
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    private readonly HashSet<string> files = new(source.IndexedNames, Paths);
    private readonly Dictionary<string, string?> cache = new(Paths);
    private int wildcardBudget = 2_000_000;

    internal static bool Candidate(string path) => Path.GetExtension(path).ToLowerInvariant()
        is ".lr2skin" or ".json" or ".jsonskin" or ".luaskin";

    internal static bool Probe(Stream stream, string path, ref int budget)
    {
        bool csv = path.EndsWith(".lr2skin", StringComparison.OrdinalIgnoreCase);
        bool lua = path.EndsWith(".luaskin", StringComparison.OrdinalIgnoreCase);
        int limit = Math.Min(budget, csv ? 8192 : lua ? 98305 : (1 << 20) + 1);
        if (limit < 1) return false;
        using var data = new MemoryStream();
        Span<byte> block = stackalloc byte[8192];
        while (data.Length < limit)
        {
            int n = stream.Read(block[..Math.Min(block.Length, limit - (int)data.Length)]);
            if (n == 0) break;
            budget -= n;
            data.Write(block[..n]);
        }
        budget -= 128;
        var bytes = data.GetBuffer().AsSpan(0, (int)data.Length);
        if (bytes.StartsWith(Encoding.UTF8.Preamble)) bytes = bytes[3..];
        if (lua) return bytes.Length <= 98304 && bytes.IndexOf("note"u8) >= 0;
        if (csv)
        {
            foreach (var line in Encoding.ASCII.GetString(bytes).Split('\n'))
            {
                var fields = line.Split(',', 3);
                if (fields.Length >= 2 && Paths.Equals(fields[0].Trim(), "#INFORMATION"))
                    return int.TryParse(fields[1], out int type) && BmsSkinPlan.Keys(type) != 0;
            }
            return false;
        }
        if (bytes.Length > 1 << 20 || bytes.IndexOf("\"note\""u8) < 0) return false;
        try
        {
            using var document = BeatorajaPlaySkin.Parse(Encoding.UTF8.GetString(bytes));
            return BeatorajaPlaySkin.IsPlay(document.RootElement);
        }
        catch (JsonException) { return false; }
    }

    // Direct JSON drops also need a positive probe. General JSON settings are not skins.
    public static bool IsPlayJson(string path, Func<Stream> open, ref int budget)
    {
        if (budget <= 0 || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return false;
        using var stream = open();
        return Probe(stream, path, ref budget);
    }

    public string? Resolve(string parent, string reference)
    {
        string path = reference.Trim().Trim('"').Replace('\\', '/');
        if (path.Length is 0 or > 768 || path.StartsWith('/') || path.Contains(':')) return null;
        string dir = parent[..(parent.LastIndexOf('/') + 1)];
        if (cache.TryGetValue(dir + path, out var saved)) return saved;
        if (cache.Count >= 4096) throw new InvalidDataException("issue.skin.count");
        string? result = Find(dir + path) ?? Find(path);
        if (result == null && path.StartsWith("LR2files/Theme/", StringComparison.OrdinalIgnoreCase))
        {
            string suffix = path[15..];
            result = Find(suffix);
            int slash = suffix.IndexOf('/');
            if (result == null && slash >= 0)
            {
                string sub = suffix[(slash + 1)..];
                result = Find(sub) ?? Find(source.Root + sub);
            }
        }
        return cache[dir + path] = result;
    }

    private string? Find(string path)
    {
        var parts = new List<string>();
        foreach (var item in path.Split('/'))
        {
            if (item is "" or ".") continue;
            if (item == "..")
            {
                if (parts.Count == 0) return null;
                parts.RemoveAt(parts.Count - 1);
            }
            else parts.Add(item);
        }
        string clean = string.Join('/', parts);
        if (files.TryGetValue(clean, out var found)) return found;
        if (!clean.Contains('*') || (wildcardBudget -= files.Count) < 0) return null;
        return files.Where(k => FileSystemName.MatchesSimpleExpression(clean, k, true)).Min(Paths);
    }
}
