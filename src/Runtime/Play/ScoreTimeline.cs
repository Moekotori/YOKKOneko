namespace YokkoNeko.Runtime.Play;

// Frozen after replay simulation. Readers use chart time, including after a
// pause, retry, or an offset change. No samples before the first judgement.
public sealed class ScoreTimeline
{
    private readonly List<(double At, int Score)> points = [];

    internal void Append(double at, int score)
    {
        if (points.Count != 0)
        {
            var last = points[^1];
            if (last.Score == score) return;
            if (at <= last.At)
            {
                points[^1] = (last.At, score);
                return;
            }
        }
        points.Add((at, score));
    }

    public int At(double time)
    {
        int lo = 0, hi = points.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (points[mid].At <= time) lo = mid + 1;
            else hi = mid;
        }
        return lo == 0 ? 0 : points[lo - 1].Score;
    }
}
