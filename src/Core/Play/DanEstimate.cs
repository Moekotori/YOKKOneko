using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// Course equivalents for the selected chart, independent of player scores.
public readonly record struct DanEstimate(string? Reform, string? LongNote, string? Regular = null)
{
    // MinaCalc v515 overall MSD of the 4K REFORM marathons (sets 1079991 and
    // 1079998). Average the two editions of 6th. No hold tails enter this scale.
    private static readonly DanCourse[] ReformCourses =
    [
        new(5.79, "Intro 1"), new(9.45, "Intro 2"), new(13.04, "Intro 3"),
        new(15.37, "1"), new(17.08, "2"), new(17.21, "3"), new(19.82, "4"), new(21.43, "5"),
        new(23.49, "6"), new(24.34, "7"), new(25.12, "8"), new(26.23, "9"), new(26.40, "10"),
        new(27.75, "Alpha"), new(27.92, "Beta"), new(30.89, "Gamma"), new(32.26, "Delta"),
        new(34.88, "Epsilon")
    ];

    // 4K LN Dan Courses v2. Use the marathons where available and smoothed
    // medians of the four stage packs elsewhere. Sunny includes releases and
    // overlap. Adding MSD / 16 gives head difficulty roughly 20% of the weight.
    private static readonly DanCourse[] LongNoteCourses =
    [
        new(4.06, "1"), new(4.85, "2"), new(5.25, "3"), new(5.55, "4"), new(5.85, "5"),
        new(6.28, "6"), new(6.92, "7"), new(7.00, "8"), new(7.44, "9"), new(7.89, "10"),
        new(8.28, "Yoake"), new(8.57, "Yuugure"), new(9.05, "Yoru"), new(9.73, "Yami"),
        new(10.20, "Yume")
    ];

    public static DanEstimate Estimate(ChartPattern pattern, PatternRows rows, PlayChart chart, ManiaModSet mods,
        ChartDifficulty rating, CancellationToken token)
    {
        if (pattern.Primary == PatternSkill.None) return default;
        // Isolated holds on a rice chart are not a sample of LN technique.
        int normalHolds = rows.Keys == 7 ? rows.NormalHolds : chart.NormalHolds;
        bool rateHolds = pattern.HoldRatio >= .20 && normalHolds >= 8;
        if (rows.SevenKeyNotes is { } notes)
            return SevenKeyDan.Estimate(notes, chart, mods, rateHolds, token);

        if (chart.Keys != 4 || pattern.Msd == null) return default;
        double msd = pattern.Msd[0];
        string reform = DanCourse.Nearest(ReformCourses, msd);
        if (!rateHolds) return new(reform, null);

        // Never interpret the alternative Neko scale as Sunny stars.
        double? sunny = rating.Algorithm == StarAlgorithm.Sunny
            ? rating.Stars : SunnyStars.Calculate(chart, mods, token);
        return new(reform, sunny is > 0 ? DanCourse.Nearest(LongNoteCourses, sunny.Value + msd / 16) : null);
    }
}
