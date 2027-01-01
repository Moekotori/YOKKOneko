using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

// Only catalog set IDs are eligible. A pasted package URL stays on its original host.
public static class OsuMirrors
{
    private static readonly (string Name, string Prefix)[] Sites =
    [
        ("Sayobot", "https://dl.sayobot.cn/beatmaps/download/full/"),
        ("Beatconnect", "https://beatconnect.io/b/"),
        ("Mino", "https://catboy.best/d/"),
        ("osu.direct", "https://osu.direct/api/d/"),
        ("Nerinyan", "https://api.nerinyan.moe/d/")
    ];

    public static string[] Names => Sites.Select(site => site.Name).ToArray();

    public static ChartOffer Course(DanPack pack) => new(ChartFormat.OsuMania, pack.Title, "", "", pack.Ranks,
        ForSet(pack.SetId), new($"https://osu.ppy.sh/beatmapsets/{pack.SetId}"), pack.SetId)
    {
        Filtered = true, RequireAllDifficulties = true,
        Difficulties = pack.Maps.Select(map => new ChartDifficulty(pack.Keys, 0, map.Id, map.Version)).ToArray()
    };
    internal static ChartSource[] ForSet(int setId) => Sites
        .Select(site => new ChartSource(site.Name, new Uri(site.Prefix + setId))).ToArray();
}
