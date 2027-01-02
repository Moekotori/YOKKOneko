using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// Course equivalents for the selected chart, independent of player scores.
public readonly record struct DanEstimate(string? Reform, string? LongNote, string? Regular = null)
{
    public string? MixedRoute { get; init; }
    public double? Numeric { get; init; }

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
        ChartDifficulty? rating, CancellationToken token)
    {
        if (pattern.Primary == PatternSkill.None) return default;
        // Isolated holds on a rice chart are not a sample of LN technique.
        int normalHolds = rows.Keys == 7 ? rows.NormalHolds : chart.NormalHolds;
        bool rateHolds = pattern.HoldRatio >= .20 && normalHolds >= 8;
        if (rows.SevenKeyNotes is { } notes)
            return SevenKeyDan.Estimate(notes, chart, mods, rateHolds, token);

        if (chart.Keys != 4 || pattern.Msd == null) return default;
        double msd = pattern.Msd[0];
        var reform = ReformDan.Estimate(msd);
        if (!rateHolds) return reform;

        // Only Sunny stars can be compared with the LN course thresholds.
        double? sunny = rating is { Algorithm: StarAlgorithm.Sunny } known
            ? known.Stars : SunnyStars.Calculate(chart, mods, token);
        return sunny is > 0
            ? reform with { LongNote = DanCourse.Nearest(LongNoteCourses, sunny.Value + msd / 16) }
            : reform;
    }
}
