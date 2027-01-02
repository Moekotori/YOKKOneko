namespace YokkoNeko.Core.Play;

// DanOverlay's accWorth and short-sample prior (8DOUL, MIT, see DanOverlay.NOTICE.txt).
// Mixed centres each rank on an integer. Keep fifths as integers so the HUD
// can compare sublevels without formatting them on every judgement.
public static class DanPerformance
{
    public const double Reference = .96;
    private static readonly double[] Bonus = [0, .25, .85, 1.55, 2.5];

    public static int Fifths(double map, double accuracy, int judged, int total)
    {
        // Taper the 150 reference judgements away over the remaining notes.
        // A completed play uses its exact accuracy, including on short maps.
        double prior = 150 * Math.Clamp(1 - judged / (double)Math.Max(1, total), 0, 1);
        double acc = judged <= 0 ? Reference :
            (judged * Math.Clamp(accuracy, 0, 1) + prior * Reference) / (judged + prior);
        double delta;
        if (acc < Reference)
            delta = -Math.Log((1 - acc) / (1 - Reference)) / .35;
        else
        {
            double excess = (acc - Reference) * 100;
            int step = Math.Min(3, (int)excess);
            delta = Bonus[step] + (Bonus[step + 1] - Bonus[step]) * (excess - step);
        }
        return (int)Math.Floor((map + delta) * 5 + .5 + 1e-9);
    }
}
