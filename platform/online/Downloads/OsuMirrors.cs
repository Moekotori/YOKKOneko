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
    internal static ChartSource[] ForSet(int setId) => Sites
        .Select(site => new ChartSource(site.Name, new Uri(site.Prefix + setId))).ToArray();
}
