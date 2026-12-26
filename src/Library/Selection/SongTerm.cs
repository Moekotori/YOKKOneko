using System.Globalization;
using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// Parse links and numeric comparisons once per query, not once per difficulty.
internal readonly record struct SongTerm(string Text, string Field, string Op, double Number)
{
    public bool Plain => Field.Length == 0;
    public static SongTerm[] Split(string search) => string.IsNullOrWhiteSpace(search) ? [] :
        Array.ConvertAll(search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), Parse);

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
        int start = text.AsSpan().IndexOfAny("<>=!");
        if (start > 0 && start + 1 < text.Length)
        {
            string field = text[..start].ToLowerInvariant();
            field = field switch { "key" => "keys", "star" or "sr" => "stars", _ => field };
            int end = start + (text[start + 1] == '=' ? 2 : 1);
            string op = text[start..end];
            if (field is "id" or "set" or "keys" or "cs" or "ar" or "od" or "hp" or "stars" or "bpm" or "length"
                && op is "=" or "==" or "!=" or "<" or "<=" or ">" or ">="
                && Value(text.AsSpan(end), field == "length") is double value)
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

    public bool Matches(IndexedChart chart)
    {
        var m = chart.Metadata;
        if (Plain)
        {
            if (Number > 0 && m.Osu != null && (m.BeatmapId == Number || m.BeatmapSetId == Number)) return true;
            foreach (string? field in new SongText(chart))
                if (field?.Contains(Text, StringComparison.OrdinalIgnoreCase) == true) return true;
            return Text.Equals(SongText.Width(m.PlayKeys), StringComparison.OrdinalIgnoreCase) ||
                m.Keys == 5 && Text.Equals("5k", StringComparison.OrdinalIgnoreCase);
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
        int comparison = Math.Abs(x - Number) < .0001 ? 0 : x.CompareTo(Number);
        return Op switch
        {
            "<" => comparison < 0, "<=" => comparison <= 0,
            ">" => comparison > 0, ">=" => comparison >= 0,
            "!=" => comparison != 0, _ => comparison == 0
        };
    }
}
