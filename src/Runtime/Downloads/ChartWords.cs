using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

// Keep quoted values together. Links are opaque: their path, query and fragment stay unchanged.
internal static class ChartWords
{
    public static IEnumerable<string> Split(string text)
    {
        bool quoted = false;
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '"') quoted = !quoted;
            if (quoted || !char.IsWhiteSpace(text[i])) continue;
            if (i > start) yield return text[start..i];
            start = i + 1;
        }
        if (start < text.Length) yield return text[start..];
    }

    public static string Field(string name) => name.ToLowerInvariant() switch
    {
        "歌名" or "曲名" or "name" => "title",
        "艺人" or "艺术家" or "歌手" => "artist",
        "作者" or "谱师" or "creator" or "author" => "mapper",
        "难度名" or "difficulty" or "version" => "diff",
        "标签" or "tags" => "tag",
        "来源" => "source",
        "曲风" => "genre",
        "键数" => "key",
        "星级" => "stars",
        "等级" => "level",
        "时长" or "duration" or "time" => "length",
        "物量" or "objects" => "notes",
        "长条" or "长条率" or "ln%" or "holdratio" => "ln",
        "曲目数" => "songs",
        "状态" => "status",
        "已下载" => "installed",
        "格式" => "ext",
        _ => name.ToLowerInvariant()
    };

    public static string TimeRange(string value)
    {
        if (!value.Contains(':')) return value;
        string[] bounds = value.Split(["..", "-"], StringSplitOptions.None);
        for (int i = 0; i < bounds.Length; i++)
        {
            if (!bounds[i].Contains(':')) continue;
            if (bounds[i].Split(':') is not [var minutes, { Length: 2 } seconds] ||
                !minutes.All(char.IsAsciiDigit) || !seconds.All(char.IsAsciiDigit) ||
                !int.TryParse(minutes, out int m) || m > 1440 || !int.TryParse(seconds, out int s) || s >= 60)
                return value;
            bounds[i] = (m * 60 + s).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return string.Join("..", bounds);
    }

    public static bool Supports(string field, ChartFormat format, ChartListing listing)
    {
        if (format == ChartFormat.Malody) return false;
        if (field is "title" or "any") return true;
        if (field == "songs") return listing == ChartListing.OsuPacks || format == ChartFormat.Etterna;
        if (listing == ChartListing.OsuPacks) return field == "mapper";
        if (format == ChartFormat.Etterna) return false;
        return field switch
        {
            "artist" or "diff" => true,
            "genre" => format == ChartFormat.Bms,
            "mapper" or "tag" or "source" or "ln" => format is ChartFormat.OsuMania or ChartFormat.Quaver,
            _ => false
        };
    }
}
