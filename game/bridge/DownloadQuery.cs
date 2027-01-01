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
        nameof(ChartFormat.Bms) or "Pms" => ChartFormat.Bms,
        nameof(ChartFormat.Quaver) => ChartFormat.Quaver,
        nameof(ChartFormat.Etterna) or "StepMania" => ChartFormat.Etterna,
        nameof(ChartFormat.Malody) => ChartFormat.Malody,
        _ => throw new DownloadException("query")
    };
    internal static ChartListing Listing(string source) => source switch
    {
        "OsuPacks" => ChartListing.OsuPacks,
        "Pms" => ChartListing.Pms,
        "StepMania" => ChartListing.StepMania,
        _ => ChartListing.Default
    };

    public int ManiaKeyLimit() => ChartMetadata.MaxManiaKeys;

    private static ChartQuery Parse(string source, string text) =>
        ChartQuery.Parse(Format(source), text, Listing(source));

    private static Vector2 Bounds(ChartRange range) => new((float)(range.Min ?? -1), (float)(range.Max ?? -1));

    public Dictionary Read(string source, string text)
    {
        var query = Parse(source, text);
        return new()
        {
            ["word"] = query.Text, ["keys"] = query.Keys, ["minimum"] = query.Minimum ?? -1,
            ["maximum"] = query.Maximum ?? -1, ["problem"] = query.Problem, ["filtered"] = query.Filtered,
            ["bpm"] = Bounds(query.Tempo), ["length"] = Bounds(query.Length), ["notes"] = Bounds(query.Notes),
            ["ratingField"] = query.RatingField, ["nineKeys"] = query.NineKeys,
            ["category"] = query.Listing == ChartListing.StepMania ? query.PackType :
                query.Format == ChartFormat.Bms ? query.Extension : query.ListingStatus,
            ["hideInstalled"] = query.HideInstalled, ["onlyInstalled"] = query.OnlyInstalled,
            ["extraCount"] = (query.Tempo.Active ? 1 : 0) + (query.Length.Active ? 1 : 0) +
                (query.Notes.Active ? 1 : 0)
        };
    }

    public string Compose(string source, string text, int keys, double minimum, double maximum) =>
        (Parse(source, text).SelectKeys(keys) with
        {
            Minimum = minimum < 0 ? null : minimum, Maximum = maximum < 0 ? null : maximum
        }).Compose();

    public string SetCategory(string source, string text, string category)
    {
        var query = Parse(source, text);
        var updated = query.Listing == ChartListing.StepMania ? query with { PackType = category } :
            query.Format == ChartFormat.Bms ? query.SelectExtension(category) : query with { Status = category };
        return updated.Compose();
    }

    public string SetHideInstalled(string source, string text, bool hide) =>
        (Parse(source, text) with { HideInstalled = hide, OnlyInstalled = false }).Compose();

    public string SetOnlyInstalled(string source, string text, bool only) =>
        (Parse(source, text) with { HideInstalled = false, OnlyInstalled = only }).Compose();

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

    public bool Matches(string source, string text, Dictionary row, Dictionary chart, string category)
    {
        var query = Parse(source, text);
        var item = new ChartOffer(query.Format, row["title"].AsString(), row["artist"].AsString(),
            row["credit"].AsString(), "", [], null)
        {
            SongCount = row["songs"].AsInt32(),
            Tags = row.TryGetValue("tags", out var tags) ? tags.AsString() : "",
            Origin = row.TryGetValue("origin", out var origin) ? origin.AsString() : "",
            PackTag = row.TryGetValue("tag", out var tag) ? tag.AsString() : null
        };
        if (!query.MatchesListing(item) || !query.MatchesInstall(row["installed"].AsBool())) return false;
        if (query.OsuPacks) return true;
        return (query.PackType == "" || query.PackType == category)
            && (query.Format is ChartFormat.Bms or ChartFormat.Etterna || query.ListingStatus == "all" || query.ListingStatus == category)
            && query.Matches(chart["keys"].AsInt32(), chart["rating"].AsDouble(), chart["bpm"].AsDouble(),
                chart["seconds"].AsInt32(), chart["notes"].AsInt32(), category, chart["name"].AsString(),
                chart.TryGetValue("holds", out var holds) ? holds.AsInt32() : null);
    }
}
