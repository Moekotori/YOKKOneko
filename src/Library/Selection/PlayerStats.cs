using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

public sealed record PlayerStats(int Plays, long Points, long TimeMs, int Combo, double Accuracy,
    int FourKeys, int SevenKeys, double[] FourTrend, double[] SevenTrend, double[] Recent)
{
    public static PlayerStats Read(IEnumerable<LocalScore> scores, StarAlgorithm algorithm = StarAlgorithm.Sunny)
    {
        var rows = scores.OrderBy(s => s.Played).ToArray();
        return new(rows.Length, rows.Sum(s => (long)s.Score), rows.Sum(s => (long)Math.Max(0, s.DurationMs)),
            rows.Length > 0 ? rows.Max(s => s.Combo) : 0, rows.Length > 0 ? rows.Average(s => s.Accuracy) : 0,
            rows.Count(s => s.Keys == 4), rows.Count(s => s.Keys == 7),
            Trend(rows, 4, algorithm), Trend(rows, 7, algorithm), rows.TakeLast(40).Select(s => s.Accuracy).ToArray());
    }

    // Rolling average over up to ten rated passes per key mode. Missing legacy ratings are unknown.
    internal static double[] Trend(LocalScore[] rows, int keys, StarAlgorithm algorithm)
    {
        var window = new Queue<double>();
        var trend = new List<double>();
        foreach (var row in rows.Where(s => s.Keys == keys && s.StarSystem == algorithm && s.Difficulty > 0).TakeLast(49))
        {
            window.Enqueue(row.Difficulty * row.Accuracy * row.Accuracy);
            if (window.Count > 10) window.Dequeue();
            trend.Add(window.Average());
        }
        return trend.TakeLast(40).ToArray();
    }
}
