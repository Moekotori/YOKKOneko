using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

// A search is one conjunction. All per-chart conditions must match the same difficulty.
public sealed record ChartQuery(ChartFormat Format, string Text, int Keys = 0, double? Minimum = null,
    double? Maximum = null, string Problem = "")
{
    public ChartRange Tempo { get; init; }
    public ChartRange Length { get; init; }
    public ChartRange Notes { get; init; }
    public string Status { get; init; } = "";
    public string Extension { get; init; } = "";
    public bool HideInstalled { get; init; }
    public bool OsuPacks { get; init; }
    public bool DifficultyFiltered => Keys != 0 || Minimum != null || Maximum != null || Tempo.Active ||
        Length.Active || Notes.Active || Extension.Length != 0;
    public bool Filtered => DifficultyFiltered || Status.Length != 0 || HideInstalled;
    public string ListingStatus => Status.Length > 0 ? Status :
        Format == ChartFormat.Quaver || Text.Length == 0 ? "ranked" : "all";
    public string RatingField => Format switch
    {
        ChartFormat.Quaver => "rating", ChartFormat.Etterna => "msd", ChartFormat.Bms => "level", _ => "stars"
    };

    public bool Matches(int keys, double rating, double bpm = 0, int seconds = 0, int notes = 0, string extension = "") =>
        (Keys == 0 || keys == Keys) && new ChartRange(Minimum, Maximum).Matches(rating) &&
        Tempo.Matches(bpm) && Length.Matches(seconds) && Notes.Matches(notes) &&
        (Extension.Length == 0 || Extension.Equals(extension.TrimStart('.'), StringComparison.OrdinalIgnoreCase));

    public static ChartQuery Parse(ChartFormat format, string text, bool osuPacks = false)
    {
        bool bms = format == ChartFormat.Bms;
        var words = new List<string>();
        int keys = 0;
        ChartRange rating = default, tempo = default, length = default, notes = default;
        string problem = "", status = "", extension = "";
        bool hideInstalled = false;
        foreach (string word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string term = word.Length is 2 or 3 && word[^1] is 'K' or 'k' && char.IsAsciiDigit(word[0]) &&
                char.IsAsciiDigit(word[^2]) ? "key=" + word[..^1] : word;
            int start = term.AsSpan().IndexOfAny("<>=!");
            string field = start > 0 ? term[..start].ToLowerInvariant() : "";
            if (field is not ("key" or "keys" or "cs" or "star" or "stars" or "sr" or "lv" or "level"
                or "rating" or "dr" or "msd" or "bpm" or "length" or "notes" or "status" or "ext" or "installed"))
            {
                words.Add(word);
                continue;
            }
            int end = start + 1;
            if (end < term.Length && term[end] == '=') end++;
            string op = term[start..end];
            string value = term[end..];
            if (osuPacks && field != "installed")
            {
                problem = "osu_pack_filters";
                continue;
            }
            if (format == ChartFormat.Malody ||
                format == ChartFormat.Etterna && field is not ("msd" or "rating" or "installed"))
            {
                problem = format == ChartFormat.Malody ? "direct_filter" : "pack_filters";
                continue;
            }
            if (field is "key" or "keys" or "cs")
            {
                int width = value switch
                {
                    "7" => 7, "4" when !bms => 4, "5" when bms => 5,
                    "10" when bms => 10, "14" when bms => 14, _ => 0
                };
                if (op is not ("=" or "==") || width == 0 || keys != 0 && keys != width)
                    problem = bms ? "bms_keys" : "osu_keys";
                else keys = width;
                continue;
            }

            switch (field)
            {
                case "bpm":
                    if (!tempo.TryIntersect(op, value, false, 9999, out tempo)) problem = "number_range";
                    break;
                case "length":
                    if (bms) problem = "length_osu";
                    else if (!length.TryIntersect(op, value, true, 86400, out length)) problem = "number_range";
                    break;
                case "notes":
                    if (!notes.TryIntersect(op, value, true, 999999, out notes)) problem = "number_range";
                    break;
                case "status":
                    value = value.ToLowerInvariant();
                    if (format == ChartFormat.Quaver)
                    {
                        if (op is not ("=" or "==") || value is not ("ranked" or "unranked") ||
                            status != "" && status != value) problem = "quaver_status";
                        else status = value;
                    }
                    else if (bms || op is not ("=" or "==") || value is not ("all" or "ranked" or "loved"
                        or "qualified" or "pending" or "graveyard") || status != "" && status != value)
                        problem = "status_error";
                    else status = value;
                    break;
                case "ext":
                    value = value.TrimStart('.').ToLowerInvariant();
                    if (!bms || op is not ("=" or "==") || value is not ("bms" or "bme" or "bml" or "bmson") ||
                        extension != "" && extension != value) problem = "extension_error";
                    else extension = value;
                    break;
                case "installed":
                    if (op is not ("=" or "==") || value.ToLowerInvariant() is not ("no" or "false" or "0"))
                        problem = "installed_error";
                    else hideInstalled = true;
                    break;
                default:
                    if (bms && field is not ("lv" or "level")) problem = "bms_level";
                    else if (format == ChartFormat.OsuMania && field is not ("star" or "stars" or "sr")) problem = "osu_stars";
                    else if (format == ChartFormat.Quaver && field is not ("rating" or "dr")) problem = "quaver_rating";
                    else if (!rating.TryIntersect(op, value, bms, 999, out rating, format == ChartFormat.OsuMania))
                        problem = "range";
                    break;
            }
        }
        return new(format, string.Join(' ', words), keys, rating.Min, rating.Max, problem)
        {
            Tempo = tempo, Length = length, Notes = notes, Status = status,
            Extension = extension, HideInstalled = hideInstalled, OsuPacks = osuPacks
        };
    }

    public string Compose()
    {
        var terms = new List<string>();
        if (Text.Length != 0) terms.Add(Text);
        if (Keys > 0) terms.Add($"key={Keys}");
        new ChartRange(Minimum, Maximum).Append(terms, RatingField, Format == ChartFormat.OsuMania);
        if (Status.Length != 0) terms.Add("status=" + Status);
        if (Extension.Length != 0) terms.Add("ext=" + Extension);
        Tempo.Append(terms, "bpm");
        Length.Append(terms, "length");
        Notes.Append(terms, "notes");
        if (HideInstalled) terms.Add("installed=no");
        return string.Join(' ', terms);
    }
}
