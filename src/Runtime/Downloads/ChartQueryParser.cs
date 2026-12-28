using System.Globalization;
using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

// Interpret a single query in its catalog context before making any remote request.
internal static class ChartQueryParser
{
    public static ChartQuery Parse(ChartFormat format, string text, ChartListing listing = ChartListing.Default)
    {
        bool bms = format == ChartFormat.Bms;
        bool pms = listing == ChartListing.Pms;
        bool step = listing == ChartListing.StepMania;
        if (pms && !bms || step && format != ChartFormat.Etterna ||
            listing == ChartListing.OsuPacks && format != ChartFormat.OsuMania)
            throw new DownloadException("query");
        var words = new List<string>();
        var fields = new List<ChartTextRules.Rule>();
        int keys = 0;
        ChartRange rating = default, tempo = default, length = default, notes = default;
        ChartRange longNotes = default, songs = default;
        string problem = "", status = "", extension = "", packType = "";
        bool hideInstalled = false, onlyInstalled = false;
        foreach (string word in ChartWords.Split(text))
        {
            string term = !step && word.Length is 2 or 3 && word[^1] is 'K' or 'k' && char.IsAsciiDigit(word[0]) &&
                char.IsAsciiDigit(word[^2]) ? "key=" + word[..^1] : word;
            int start = term.AsSpan().IndexOfAny("<>=!:");
            int end = start + 1;
            if (start > 0 && end < term.Length && term[end] == '=') end++;
            string field = start > 0 ? ChartWords.Field(term[..start]) : "";
            string op = start > 0 ? term[start..end].Replace(':', '=') : "";
            string value = term[end..];
            if (word.StartsWith('"') || word.Length > 1 && word[0] == '-' && !char.IsDigit(word[1]))
            {
                field = "any";
                op = word[0] == '-' ? "!=" : "=";
                value = op == "!=" ? word[1..] : word;
            }
            if (ChartTextRules.TryRead(word, field, op, value, out var rule))
            {
                if (!ChartWords.Supports(field, format, listing)) problem = "field_source";
                else if (rule == null) problem = "field_value";
                else fields.Add(rule);
                continue;
            }
            if (field is "ln" or "songs")
            {
                if (!ChartWords.Supports(field, format, listing)) problem = "field_source";
                else if (field == "ln")
                {
                    string percent = value.EndsWith('%') ? value[..^1] : value;
                    if (!longNotes.TryIntersect(op, percent, false, 100, out longNotes, allowZero: true))
                        problem = "ln_range";
                }
                else if (!songs.TryIntersect(op, value, true, 999999, out songs)) problem = "number_range";
                continue;
            }
            if (!(step && field == "type") && field is not ("key" or "keys" or "cs" or "star" or "stars" or "sr" or "lv" or "level"
                or "rating" or "dr" or "msd" or "bpm" or "length" or "notes" or "status" or "ext" or "installed"))
            {
                words.Add(word);
                continue;
            }
            if (step && field != "installed")
            {
                value = value.ToLowerInvariant();
                if (field != "type" || op is not ("=" or "==") ||
                    value is not ("keyboard" or "itg" or "ddr" or "pad" or "mixed") ||
                    packType != "" && packType != value) problem = "step_filters";
                else packType = value;
                continue;
            }
            if (listing == ChartListing.OsuPacks && field != "installed")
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
                int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int width);
                bool allowed = format switch
                {
                    ChartFormat.OsuMania => width is >= 1 and <= ChartMetadata.MaxManiaKeys,
                    ChartFormat.Quaver => width is 4 or 7,
                    ChartFormat.Bms => width is 5 or 7 or 9 or 10 or 14,
                    _ => false
                };
                if (pms && width != 9) problem = "pms_filters";
                else if (!allowed || op is not ("=" or "==") || keys != 0 && keys != width)
                    problem = bms ? "bms_keys" : format == ChartFormat.Quaver ? "quaver_keys" : "osu_keys";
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
                    else if (!length.TryIntersect(op, ChartWords.TimeRange(value), true, 86400, out length)) problem = "number_range";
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
                    if (pms && value is not ("pms" or "bmson")) problem = "pms_filters";
                    else if (!bms || op is not ("=" or "==") || value is not ("bms" or "bme" or "bml" or "bmson" or "pms") ||
                        extension != "" && extension != value) problem = "extension_error";
                    else extension = value;
                    break;
                case "installed":
                    bool? has = value.ToLowerInvariant() switch
                    {
                        "yes" or "true" or "1" or "是" => true, "no" or "false" or "0" or "否" => false, _ => null
                    };
                    if (op == "!=") has = !has;
                    if (op is not ("=" or "==" or "!=") || has == null ||
                        has.Value && hideInstalled || !has.Value && onlyInstalled) problem = "installed_error";
                    else if (has.Value) onlyInstalled = true;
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
        if (!ChartQuery.Compatible(keys, extension)) problem = "pms_filters";
        return new(format, string.Join(' ', words), keys, rating.Min, rating.Max, problem)
        {
            Tempo = tempo, Length = length, Notes = notes, Status = status,
            Extension = extension, HideInstalled = hideInstalled, OnlyInstalled = onlyInstalled, Listing = listing,
            LongNotePercent = longNotes, Songs = songs, Fields = fields.Count == 0 ? ChartTextRules.Empty : new(fields),
            PackType = packType
        };
    }
}
