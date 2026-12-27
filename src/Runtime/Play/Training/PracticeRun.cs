namespace YokkoNeko.Runtime.Play;

public readonly record struct PracticeStats(int Attempts, double PlayedMs, double Furthest,
    int BestCombo, double? BestAccuracy, int Retries);

// A run covers one manual launch, including retries and automatic loops.
// Keep only five completed accuracies. A retry at the first chord cannot
// turn a partial 100% into a personal best for the whole passage.
public sealed class PracticeRun
{
    private readonly double[] trend = new double[5];
    private int completed, attempts, combo;
    private double elapsed, furthest;
    private double? best;
    private bool active;
    public ReadOnlySpan<double> Trend => trend.AsSpan(0, completed);

    internal void Start()
    {
        attempts++;
        active = true;
    }

    internal void End(PlaySession session)
    {
        if (!active) return;
        var record = Read(session);
        elapsed = record.PlayedMs;
        furthest = record.Furthest;
        combo = record.BestCombo;
        active = false;
        var judge = session.Judge;
        if (judge.Failed || judge.Result.Count != judge.Total || judge.Result.Judged == 0) return;
        double accuracy = judge.Result.Accuracy;
        best = Math.Max(best ?? 0, accuracy);
        if (completed == trend.Length)
            Array.Copy(trend, 1, trend, 0, --completed);
        trend[completed++] = accuracy;
    }

    internal PracticeStats Read(PlaySession session)
    {
        if (!active) return new(attempts, elapsed, furthest, combo, best, session.Retries);
        var range = session.Plan.Practice;
        double start = range?.StartMs ?? 0;
        double end = range?.EndMs ?? session.Chart.EndMs;
        var result = session.Judge.Result;
        double progress = result.Count == session.Judge.Total ? 1 :
            Math.Clamp((session.Judge.TimeMs - start) / Math.Max(1, end - start), 0, 1);
        return new(attempts, elapsed + session.PlayedMs, Math.Max(furthest, progress),
            Math.Max(combo, result.MaxCombo), best, session.Retries);
    }
}
