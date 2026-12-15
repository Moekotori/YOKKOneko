using System.Globalization;

namespace YokkoNeko.Import.Skins;

internal sealed class IniSection(string name) : Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    public string Name => name;
    public static List<IniSection> Parse(string text)
    {
        var current = new IniSection("");
        var sections = new List<IniSection> { current };
        foreach (var raw in text.AsSpan().EnumerateLines())
        {
            var line = raw.Trim();
            int comment = line.IndexOf("//");
            if (comment >= 0) line = line[..comment].TrimEnd();
            if (line.IsEmpty || line[0] is '#' or ';') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                current = new(line[1..^1].Trim().ToString().ToLowerInvariant());
                sections.Add(current);
                continue;
            }
            int split = line.IndexOfAny(':', '=');
            if (split > 0 && split < 128 && line.Length < 4096)
                current[line[..split].Trim().ToString()] = line[(split + 1)..].Trim().ToString();
        }
        return sections;
    }

    public string Value(string key, string fallback = "") =>
        TryGetValue(key, out var s) && s.Length > 0 ? s : fallback;
    public float Number(string key, float fallback, float low = 0, float high = 480) =>
        NumberOf(Value(key), fallback, low, high);
    private static float NumberOf(string s, float fallback, float low, float high) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) && float.IsFinite(n)
            ? Math.Clamp(n, low, high) : fallback;
    public float[] List(string key, int count, float fallback, float low = 0, float high = 100)
    {
        var parts = Value(key).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return Enumerable.Range(0, count).Select(i => parts.Length == 0 ? fallback :
            NumberOf(parts[Math.Min(i, parts.Length - 1)], fallback, low, high)).ToArray();
    }
    public bool Flag(string key, bool fallback = false) => Value(key).ToLowerInvariant() switch
    {
        "1" or "true" => true, "0" or "false" => false, _ => fallback
    };
    public uint Color(string key, uint fallback)
    {
        if (!ContainsKey(key)) return fallback;
        var c = List(key, 4, 255, 0, 255);
        return (uint)c[0] << 24 | (uint)c[1] << 16 | (uint)c[2] << 8 |
            (Value(key).Count(ch => ch == ',') >= 3 ? (uint)c[3] : 255u);
    }
}
