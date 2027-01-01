namespace YokkoNeko.Core.Play;

internal static class ReformDan
{
    // Offline fallback for callers without a Mixed host. MinaCalc v515
    // overall MSD, sets 1079991 and 1079998 at 1x, averaging both sixths.
    private static readonly DanCourse[] Marathons =
    [
        new(5.79, "Intro 1"), new(9.45, "Intro 2"), new(13.04, "Intro 3"),
        new(15.37, "1"), new(17.08, "2"), new(17.21, "3"), new(19.82, "4"), new(21.43, "5"),
        new(23.49, "6"), new(24.34, "7"), new(25.12, "8"), new(26.23, "9"), new(26.40, "10"),
        new(27.75, "Alpha"), new(27.92, "Beta"), new(30.89, "Gamma"), new(32.26, "Delta"),
        new(34.88, "Epsilon")
    ];

    public static DanEstimate Estimate(double msd) => new(DanCourse.Nearest(Marathons, msd), null);
}
