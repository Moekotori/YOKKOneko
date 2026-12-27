using YokkoNeko.Core;
using System.Globalization;
using System.Text.Json;

namespace YokkoNeko.Import;

// Legacy camel-case fields and current snake-case fields share one conversion path.
internal static class BmsonData
{
    public static JsonElement Field(JsonElement obj, string name, string? old = null) =>
        obj.ValueKind == JsonValueKind.Object && (obj.TryGetProperty(name, out var value) ||
        old != null && obj.TryGetProperty(old, out value)) ? value : default;

    public static IEnumerable<JsonElement> Items(JsonElement obj, string name, string? old = null)
    {
        var field = Field(obj, name, old);
        if (field.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return [];
        if (field.ValueKind != JsonValueKind.Array || field.GetArrayLength() > 250_000)
            throw new InvalidDataException(Issue.With("issue.bmson.array", name));
        return field.EnumerateArray();
    }

    public static string? Text(JsonElement obj, string name, string? old = null)
    {
        var field = Field(obj, name, old);
        string? value = field.ValueKind == JsonValueKind.String ? field.GetString()?.Trim() : null;
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public static double Value(JsonElement obj, string name, double fallback = 0, string? old = null)
    {
        var v = Field(obj, name, old);
        if (v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return fallback;
        if ((v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double n) ||
            v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out n)) && double.IsFinite(n)) return n;
        throw new InvalidDataException(Issue.With("issue.bmson.value", name));
    }

    public static int Pulse(JsonElement item, string key = "y", string? old = null)
    {
        double y = Value(item, key, 0, old);
        return y is >= 0 and <= int.MaxValue && y == Math.Truncate(y)
            ? (int)y : throw new InvalidDataException(Issue.With("issue.bmson.position", key));
    }

    public static bool Flag(JsonElement item, string key)
    {
        var v = Field(item, key);
        return v.ValueKind == JsonValueKind.True ||
            v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) && n != 0;
    }
}
