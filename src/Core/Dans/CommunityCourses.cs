using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

// Apply these rules only to a matched edition. Similar titles and single-song
// training sets must not inherit a published challenge or its score credit.
internal static class CommunityCourses
{
    public static DanDefinition? Identify(DanPack pack, string rank, int order)
    {
        DanDefinition Course(DanFamily family, int target, DanPause pause, int? sort = null, int songs = 4) =>
            new(pack.Series, rank, new(family, target,
                family == DanFamily.Xfpsb ? JudgeStyle.OsuScoreV2 : JudgeStyle.OsuStable, pause), sort ?? order, songs);
        return pack.Series switch
        {
            "xfpsb LN Advanced" => Course(DanFamily.Xfpsb, 9650, DanPause.BetweenSongs),
            "Regular Advanced" => Course(DanFamily.RegularAdvanced, 9600, DanPause.Never),
            "Technical" => Course(DanFamily.Technical, 9600, DanPause.Anytime),
            "Axin" => Course(DanFamily.Axin, pack.SetId == 2433186 ? 9550 : 9600, DanPause.Anytime,
                AxinOrder(rank), songs: 0),
            "DIADIA Beginner" => Course(DanFamily.Diadia, 9600, DanPause.Anytime),
            "Wild 7K" => Course(DanFamily.Wild, 9600, DanPause.BetweenSongs),
            "BMS Overjoy" => Course(DanFamily.BmsOverjoy, 9500, DanPause.Anytime, songs: 0),
            // The restored sets span multiple revisions. Display a local goal.
            "Shoegazer" => Course(DanFamily.Local, 9600, DanPause.Anytime, pack.SetId switch
            {
                373146 => 5, 373154 => 6, _ => order
            }, songs: 0),
            _ => null
        };
    }

    private static int AxinOrder(string rank) => rank.ToUpperInvariant() switch
    {
        "4K - 1DAN" => 1, "4K - 2DAN" => 2, "4K - 3DAN" => 3, "4K - 4DAN" => 4, "4K - 5DAN" => 5,
        "4K - WTF DAN" => 6, "4K - 6DAN" => 7, "QI" => 8, "CHENG" => 9, "ZHUAN" => 10, "ZHE" => 11, _ => 12
    };
}
