using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// Local mania estimate, independent of the star scale selected in song select.
// Uses the 320-point accuracy and length/EZ/NF factors from osu!mania's
// ManiaPerformanceCalculator. Other judgement profiles supply their own grades.
public sealed class ManiaPerformance
{
    private readonly int[] times;
    private readonly double[] ratings;
    private readonly double multiplier;
    private readonly int holds;

    public ManiaPerformance(PlayChart chart, ManiaModSet mods, CancellationToken token = default)
    {
        holds = chart.NormalHolds;
        multiplier = (mods.Contains(ManiaModId.Easy) ? .5 : 1) * (mods.Contains(ManiaModId.NoFail) ? .75 : 1);
        var notes = ChartDifficulty.OrderedNotes(chart, token);
        times = new int[notes.Count];
        ratings = new double[notes.Count];
        for (int i = 0; i < times.Length; i++) times[i] = notes[i].StartMs;
        ManiaStars.Calculate(notes, chart, mods, token, prefixes: new(ratings));
    }

    public double StarsAt(int objectMs)
    {
        // Include all columns of a chord, including simultaneous stacked heads.
        int left = 0, right = times.Length;
        while (left < right)
        {
            int mid = left + (right - left) / 2;
            if (times[mid] > objectMs) right = mid;
            else left = mid + 1;
        }
        return left == 0 ? 0 : ratings[left - 1];
    }

    public double Maximum(bool splitHolds)
    {
        int hits = times.Length + (splitHolds ? holds : 0);
        return Estimate(int.MaxValue, new Result(hits, 0, 0, 0, hits, hits));
    }

    public double Estimate(int objectMs, in Result result)
    {
        int hits = result.Judged;
        if (hits == 0) return 0;
        double points = 320d * result.Perfect + 300d * result.Great + 200d * result.Good +
            100d * result.Ok + 50d * result.Meh;
        double quality = Math.Max(0, points / (64d * hits) - 4);
        double difficulty = Math.Pow(Math.Max(.05, StarsAt(objectMs) - .15), 2.2);
        return 8 * difficulty * quality * (1 + Math.Min(1500, hits) / 15000d) * multiplier;
    }
}
