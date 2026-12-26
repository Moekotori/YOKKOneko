using Godot;
using Godot.Collections;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Bridge;

// Also available in the standalone scene without creating the network or library adapters.
public partial class DownloadQuery : RefCounted
{
    internal static ChartFormat Format(string source) => source switch
    {
        nameof(ChartFormat.OsuMania) or "OsuPacks" => ChartFormat.OsuMania,
        nameof(ChartFormat.Bms) => ChartFormat.Bms,
        nameof(ChartFormat.Quaver) => ChartFormat.Quaver,
        nameof(ChartFormat.Etterna) => ChartFormat.Etterna,
        nameof(ChartFormat.Malody) => ChartFormat.Malody,
        _ => throw new DownloadException("query")
    };
    private static ChartQuery Parse(string source, string text) =>
        ChartQuery.Parse(Format(source), text, source == "OsuPacks");

    private static Vector2 Bounds(ChartRange range) => new((float)(range.Min ?? -1), (float)(range.Max ?? -1));

    public Dictionary Read(string source, string text)
    {
        var query = Parse(source, text);
        return new()
        {
            ["word"] = query.Text, ["keys"] = query.Keys, ["minimum"] = query.Minimum ?? -1,
            ["maximum"] = query.Maximum ?? -1, ["problem"] = query.Problem, ["filtered"] = query.Filtered,
            ["bpm"] = Bounds(query.Tempo), ["length"] = Bounds(query.Length), ["notes"] = Bounds(query.Notes),
            ["ratingField"] = query.RatingField,
            ["category"] = query.Format == ChartFormat.Bms ? query.Extension : query.ListingStatus, ["hideInstalled"] = query.HideInstalled,
            ["extraCount"] = (query.Status != "" || query.Extension != "" ? 1 : 0) +
                (query.Tempo.Active ? 1 : 0) + (query.Length.Active ? 1 : 0) +
                (query.Notes.Active ? 1 : 0) + (query.HideInstalled ? 1 : 0)
        };
    }

    public string Compose(string source, string text, int keys, double minimum, double maximum) =>
        (Parse(source, text) with
        {
            Keys = keys, Minimum = minimum < 0 ? null : minimum, Maximum = maximum < 0 ? null : maximum
        }).Compose();

    public string SetCategory(string source, string text, string category)
    {
        var query = Parse(source, text);
        var updated = query.Format == ChartFormat.Bms ? query with { Extension = category } : query with { Status = category };
        return updated.Compose();
    }

    public string SetHideInstalled(string source, string text, bool hide) =>
        (Parse(source, text) with { HideInstalled = hide }).Compose();

    public string SetBounds(string source, string text, string field, string low, string high)
    {
        var query = Parse(source, text);
        var updated = field switch
        {
            "bpm" => query with { Tempo = default },
            "length" => query with { Length = default },
            "notes" => query with { Notes = default },
            _ => query with { Minimum = null, Maximum = null }
        };
        string next = updated.Compose();
        if (low.Length > 0) next += $" {field}>={low}";
        if (high.Length > 0) next += $" {field}<={high}";
        return next.Trim();
    }

    public bool Matches(string source, string text, int keys, double rating, double bpm, int seconds, int notes,
        string category, bool installed)
    {
        var query = Parse(source, text);
        return (!query.HideInstalled || !installed) && (query.Format is ChartFormat.Bms or ChartFormat.Etterna || query.ListingStatus == "all" || query.ListingStatus == category)
            && query.Matches(keys, rating, bpm, seconds, notes, category);
    }
}
