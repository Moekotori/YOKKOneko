using YokkoNeko.Core;

namespace YokkoNeko.Windows.Discord;

// Only trusted catalog origins. Do not publish local media or URLs supplied by chart authors.
internal sealed record DiscordChart(string Site, string Page, string Cover)
{
    internal static DiscordChart? From(ChartMetadata? chart)
    {
        if (chart == null) return null;
        var map = chart.BeatmapId ?? chart.Osu?.Stable?.BeatmapId;
        var set = chart.BeatmapSetId ?? chart.Osu?.Stable?.BeatmapSetId;
        if (set is not > 0) return null;
        return chart.Format switch
        {
            ChartFormat.OsuMania => new("osu!mania",
                $"https://osu.ppy.sh/beatmapsets/{set}" + (map > 0 ? $"#mania/{map}" : ""),
                $"https://assets.ppy.sh/beatmaps/{set}/covers/card.jpg"),
            ChartFormat.Quaver => new("Quaver",
                $"https://quavergame.com/mapsets/{set}" + (map > 0 ? $"/maps/{map}" : ""),
                $"https://cdn.quavergame.com/mapsets/{set}.jpg"),
            _ => null
        };
    }
}
