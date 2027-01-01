using System.Text.Json;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal static class CatalogJson
{
    public static JsonElement Field(this JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var prop) ? prop : default;
    public static string Text(this JsonElement value, string key) =>
        value.Field(key) is { ValueKind: JsonValueKind.String } field ? field.GetString()!.Trim() : "";
    public static string Prefer(this JsonElement value, string translated, string fallback) =>
        value.Text(translated) is { Length: > 0 } text ? text : value.Text(fallback);
    public static double Number(this JsonElement value, string key) =>
        value.Field(key) is { ValueKind: JsonValueKind.Number } field && field.TryGetDouble(out double d)
            && double.IsFinite(d) ? d : 0;
    public static int Integer(this JsonElement value, string key) => (int)value.Number(key);
    // An omitted count must not turn into a falsely advertised 0% or 100% LN chart.
    public static int? HoldCount(this JsonElement row, string taps, string holds) =>
        row.Field(taps) is { ValueKind: JsonValueKind.Number } a && a.TryGetInt32(out int single) && single >= 0 &&
        row.Field(holds) is { ValueKind: JsonValueKind.Number } b && b.TryGetInt32(out int count) && count >= 0
            ? count : null;
    public static JsonElement.ArrayEnumerator Rows(this JsonElement array) => array.ValueKind == JsonValueKind.Array
        ? array.EnumerateArray() : throw new DownloadException("service");
}
