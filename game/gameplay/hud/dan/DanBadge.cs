using System;

namespace YokkoNeko.Gameplay;

// The 4K and 7K ladders diverge after tenth. Mixed uses -2..0 for Reform Intro.
internal readonly record struct DanBadge(string Name, string Glyph, string Sign)
{
    private static readonly string[] Greek =
        ["ALPHA", "BETA", "GAMMA", "DELTA", "EPSILON", "ZETA", "ETA", "THETA", "IOTA", "KAPPA"];
    private static readonly string[] Seven = ["GAMMA", "AZIMUTH", "ZENITH", "STELLIUM"];
    private static readonly string[] Steps = ["LOW", "MID-LOW", "MID", "MID-HIGH", "HIGH"];
    private static readonly string[] Signs = ["−−", "−", "", "+", "++"];

    public static DanBadge Of(int fifths, bool seven, string bound = "")
    {
        int bounded = Math.Clamp(fifths, seven ? -2 : -12, seven ? 72 : 102);
        int rank = (int)Math.Floor((bounded + 2) / 5d);
        int band = bounded - rank * 5 + 2;
        string prefix = bound.Length > 0 ? bound : fifths < bounded ? "< " : fifths > bounded ? "> " : "";
        string name, glyph;
        if (rank < 1 && !seven)
        {
            name = "INTRO " + (rank + 3);
            glyph = "I" + (rank + 3);
        }
        else if (rank <= 10)
        {
            glyph = rank.ToString();
            name = (seven ? "REGULAR " : "REFORM ") + glyph;
        }
        else
        {
            name = (seven ? Seven : Greek)[rank - 11];
            glyph = (seven ? "γAZS" : "αβγδεζηθικ")[rank - 11].ToString();
        }
        return new(prefix + name + " " + Steps[band], glyph, Signs[band]);
    }
}
