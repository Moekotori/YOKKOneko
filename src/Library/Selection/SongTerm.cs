using System.Globalization;
using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// Parse links and numeric comparisons once per query, not once per difficulty.
internal readonly record struct SongTerm(string Text, string Field, string Op, double Number, string? ValueText = null)
{
    public bool Plain => Field.Length == 0;
    public bool Visual => Field is "storyboard" or "video";
    public static SongTerm[] Split(string search)
    {
        if (string.IsNullOrWhiteSpace(search)) return [];
        List<SongTerm> result = [];
        int start = 0;
        bool quote = false;
        for (int i = 0; i <= search.Length; i++)
        {
            if (i < search.Length && search[i] == '"') quote = !quote;
            if (i < search.Length && (quote || !char.IsWhiteSpace(search[i]))) continue;
            if (i > start && search[start..i].Replace("\"", "") is { Length: > 0 } term) result.Add(Parse(term));
            start = i + 1;
        }
        return result.ToArray();
    }

    public static string WithPattern(string search, string label)
    {
        return Replace(search, "pattern", PatternTags.Parse(label) != 0 ? label : null);
    }

    public static string Replace(string search, string field, string? value)
    {
        var kept = Split(search).Where(t => t.Field != field)
            .Select(t => t.Text.Any(char.IsWhiteSpace) ? $"\"{t.Text}\"" : t.Text);
        return string.Join(' ', value == null ? kept : kept.Prepend(field + "=" + value));
    }

    private static SongTerm Parse(string text)
    {
        if (text.Contains("ppy.sh/", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(text.Contains("://") ? text : "https://" + text, UriKind.Absolute, out var url) &&
            url.Scheme is "https" or "http" && url.Host is "osu.ppy.sh" or "old.ppy.sh")
        {
            var parts = url.AbsolutePath.Trim('/').Split('/');
            if (parts.Length == 2 && int.TryParse(parts[1], out int id) && id > 0)
            {
                if (parts[0] is "b" or "beatmaps") return new(text, "id", "=", id);
                if (parts[0] is "s" or "beatmapsets")
                {
                    int slash = url.Fragment.LastIndexOf('/');
                    if (slash > 0 && int.TryParse(url.Fragment.AsSpan(slash + 1), out int chart) && chart > 0)
                        return new(text, "id", "=", chart);
                    return new(text, "set", "=", id);
                }
            }
        }
        int start = text.AsSpan().IndexOfAny("<>=!:");
        if (start > 0 && start + 1 < text.Length)
        {
            string field = text[..start].ToLowerInvariant();
            field = field switch
            {
                "dr" => "hp", "creator" or "author" => "mapper", "tags" => "tag", "key" => "keys", "star" or "sr" => "stars",
                "sb" or "osb" or "hasstoryboard" or "故事板" => "storyboard",
                "hasvideo" or "视频" => "video",
                _ => field
            };
            int end = start + (text[start + 1] is '=' or ':' ? 2 : 1);
            string op = text[start..end].Replace(':', '=');
            if (field is "has" or "-has" && op == "=")
            {
                string media = text[end..].ToLowerInvariant();
                if (media is "storyboard" or "video") return new(text, media, "=", field == "has" ? 1 : 0);
            }
            if (field is "pattern" or "skill" or "键型" && op is "=" or "==" or "!=")
                return new(text, "pattern", op, PatternTags.Parse(text[end..]));
            if (field is "sv" or "storyboard" or "video" && op is "=" or "==" or "!=")
            {
                switch (text[end..].ToLowerInvariant())
                {
                    case "yes" or "true" or "1": return new(text, field, op, 1);
                    case "no" or "false" or "0": return new(text, field, op, 0);
                }
            }
            if (end < text.Length && field is "artist" or "title" or "mapper" or "diff" or "source" or "tag" or "status" or "played" or "format" or "scratch"
                && op is "=" or "==" or "!=")
                return new(text, field, op, 0, text[end..]);
            if (field == "lastplayed" && end < text.Length)
            {
                var input = text[end..].ToLowerInvariant();
                double scale = input[^1] switch { 'h' => 1d / 24, 'w' => 7, 'm' => 30, 'y' => 365, _ => 1 };
                if (Value(input.TrimEnd('d','h','w','m','y'), false) is double days)
                    return new(text, field, op, days * scale);
            }
            var numeric = text.AsSpan(end);
            field = SkillRanges.Normalize(field);
            if (field == "acc") numeric = numeric.TrimEnd('%');
            if (field == "rate" && numeric.Length > 0 && numeric[^1] is 'x' or 'X' or '×') numeric = numeric[..^1];
            if ((SkillRanges.Index(field) >= 0 || field is "id" or "set" or "keys" or "cs" or "ar" or "od" or "hp" or "stars" or "bpm" or "length")
                && op is "=" or "==" or "!=" or "<" or "<=" or ">" or ">="
                && Value(numeric, field == "length") is double value)
                return new(text, field, op, value);
        }
        return new(text, "", "", int.TryParse(text, out int number) ? number : -1);
    }

    private static double? Value(ReadOnlySpan<char> value, bool duration)
    {
        int colon = value.IndexOf(':');
        if (duration && colon > 0 && int.TryParse(value[..colon], out int minutes) && minutes >= 0 &&
            int.TryParse(value[(colon + 1)..], out int seconds) && seconds is >= 0 and < 60)
            return 60d * minutes + seconds;
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) &&
            double.IsFinite(n) ? n : null;
    }

    public bool Matches(IndexedChart chart, SongHistory? history = null)
    {
        var m = chart.Metadata;
        if (Plain)
        {
            if (Number > 0 && m.Osu != null && (m.BeatmapId == Number || m.BeatmapSetId == Number)) return true;
            foreach (string? field in new SongText(chart))
                if (field?.Contains(Text, StringComparison.OrdinalIgnoreCase) == true) return true;
            return Text.Equals(SongText.Width(m.Keys ?? 0), StringComparison.OrdinalIgnoreCase);
        }
        if (Field == "lastplayed")
        {
            long ticks = SongGrouping.Played(chart, history);
            return ticks > 0 && MatchesNumber(Math.Floor((DateTime.UtcNow.Ticks - ticks) / (double)TimeSpan.TicksPerDay));
        }
        if (ValueText is { } value)
        {
            bool Contains(string? field) => field?.Contains(value, StringComparison.OrdinalIgnoreCase) == true;
            bool match = Field switch
            {
                "artist" => Contains(m.Artist) || Contains(m.ArtistUnicode),
                "title" => Contains(m.Title) || Contains(m.TitleUnicode),
                "mapper" => Contains(m.Creator), "diff" => Contains(m.Difficulty),
                "source" => Contains(m.Osu?.Source), "tag" => Contains(m.Osu?.Tags),
                "format" => chart.FormatName.Equals(value, StringComparison.OrdinalIgnoreCase),
                "scratch" => m.Format == ChartFormat.Bms &&
                    value.Equals(m.HasScratch ? "yes" : "no", StringComparison.OrdinalIgnoreCase),
                "status" => SongGrouping.Status(m).StartsWith(value, StringComparison.OrdinalIgnoreCase),
                "played" => value.ToLowerInvariant() switch
                {
                    "yes" or "true" or "1" => SongGrouping.Played(chart, history) > 0,
                    "no" or "false" or "0" => SongGrouping.Played(chart, history) == 0,
                    _ => false
                },
                _ => false
            };
            return match != (Op == "!=");
        }
        return MatchesNumber(NumberAt(m));
    }

    public static double LengthSeconds(ChartMetadata m) =>
        SongIndex.LengthMs(m) is > 0 and var length ? Math.Floor(length / 1000) : double.NaN;

    public double NumberAt(ChartMetadata m) => (Field switch
    {
        "id" when m.Osu != null => m.BeatmapId,
        "set" when m.Osu != null => m.BeatmapSetId,
        "keys" => m.Keys,
        "cs" => m.Osu?.CircleSize,
        "ar" => m.Osu?.ApproachRate,
        "od" => m.Osu?.OverallDifficulty,
        "hp" => m.Osu?.DrainRate,
        "stars" => m.Osu?.StarRating,
        "bpm" => m.CommonBpm ?? m.InitialBpm,
        "length" => LengthSeconds(m),
        _ => (double?)null
    }) ?? double.NaN;

    public bool MatchesNumber(double x)
    {
        if (!double.IsFinite(x)) return false;
        if (Field == "stars") x = Math.Round(x, 2);
        double tolerance = Field == "rate" ? 1e-8 : .0001;
        int comparison = Math.Abs(x - Number) < tolerance ? 0 : x.CompareTo(Number);
        return Op switch
        {
            "<" => comparison < 0, "<=" => comparison <= 0,
            ">" => comparison > 0, ">=" => comparison >= 0,
            "!=" => comparison != 0, _ => comparison == 0
        };
    }
}
