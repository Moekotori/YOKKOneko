using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// Jinjin's 7K marathons, osu!mania no-mod stars. Both scales end in set 1061136.
internal static class SevenKeyDan
{
    // Regular phases 450069, 451788, 930218. The 3rd and 4th ratings cross
    // (5.319 and 5.309), so use their midpoint and report the range.
    private static readonly DanCourse[] Regular =
    [
        new(4.022, "0"), new(4.406, "1"), new(4.727, "2"), new(5.314, "3–4"),
        new(5.671, "5"), new(5.979, "6"), new(6.430, "7"), new(6.967, "8"),
        new(7.361, "9"), new(7.559, "10"), new(8.191, "Gamma"), new(8.736, "Azimuth"),
        new(9.378, "Zenith"), new(9.784, "Stellium")
    ];

    // LN phases 450649, 895138, 1220647.
    private static readonly DanCourse[] LongNote =
    [
        new(2.831, "0"), new(2.898, "1"), new(3.895, "2"), new(4.466, "3"),
        new(4.902, "4"), new(5.243, "5"), new(6.192, "6"), new(6.823, "7"),
        new(7.296, "8"), new(8.245, "9"), new(8.422, "10"), new(9.229, "Gamma"),
        new(9.945, "Azimuth"), new(10.462, "Zenith"), new(12.071, "Stellium")
    ];

    public static DanEstimate Estimate(List<Note> notes, PlayChart chart, ManiaModSet mods,
        bool rateHolds, CancellationToken token)
    {
        // Ignore tails for Regular, retaining the centre key that MinaCalc drops.
        double heads = ManiaStars.Calculate(notes, chart, mods, token, headsOnly: true);
        string? ln = rateHolds
            ? DanCourse.Nearest(LongNote, ManiaStars.Calculate(notes, chart, mods, token)) : null;
        return new(null, ln, DanCourse.Nearest(Regular, heads));
    }
}
