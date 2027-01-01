using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Mods;

/// <summary>
/// Runtime feedback controller used by Adaptive Speed. This follows lazer's
/// eight-result moving target and 50 ms continuous damping.
/// Ported from ppy/osu ModAdaptiveSpeed.cs at
/// 9f227ed28b6c8ba46dfea1f000f778d8b2827ad0 (MIT).
/// </summary>
public sealed class ManiaAdaptiveSpeedState
{
    public const double MinimumRate = 0.4;
    public const double MaximumRate = 2.5;
    private const double minimumRelativeRate = 0.9;
    private const double maximumRelativeRate = 1.11;
    private const double missMultiplier = 0.95;
    private const int recentResultCount = 8;
    private const double dampingHalfTimeMilliseconds = 50;
    private static readonly double dampingRate =
        Math.Log(2) / dampingHalfTimeMilliseconds;

    private readonly int[] times;
    private readonly double[] recent = new double[recentResultCount];
    private double lastTime = double.NegativeInfinity;

    public ManiaAdaptiveSpeedState(PlayChart chart, double initialRate)
    {
        CurrentRate = TargetRate = initialRate;
        Array.Fill(recent, initialRate);
        var points = new HashSet<int>();
        for (int i = 0; i < chart.Keys; i++)
            foreach (var note in chart.Lane(i))
            {
                points.Add(note.StartMs);
                points.Add(note.EndMs);
            }
        times = points.Order().ToArray();
    }

    public double CurrentRate { get; private set; }
    public double TargetRate { get; private set; }

    public void Advance(double at)
    {
        AdvanceByGameplayTime(at - lastTime);
        lastTime = at;
    }

    public void Apply(int objectTime, double hitTime, Grade grade)
    {
        Advance(hitTime);
        int index = Array.BinarySearch(times, objectTime);
        if (index <= 0) return;
        double previous = times[index - 1];
        if (grade != Grade.Miss && hitTime <= previous) return;
        double relative = grade == Grade.Miss ? missMultiplier :
            Math.Clamp((objectTime - previous) / (hitTime - previous), minimumRelativeRate, maximumRelativeRate);
        Array.Copy(recent, 1, recent, 0, recent.Length - 1);
        recent[^1] = Math.Clamp(relative * CurrentRate, MinimumRate, MaximumRate);
        double sum = recent[0];
        int consistency = 0;
        for (int i = 1; i < recent.Length; i++)
        {
            sum += recent[i];
            consistency += Math.Sign(recent[i] - recent[i - 1]);
        }
        TargetRate += (sum / recent.Length - TargetRate) * Math.Abs(consistency) / (recent.Length - 1);
    }

    public void Update(double elapsedMilliseconds)
    {
        if (!double.IsFinite(elapsedMilliseconds)
            || elapsedMilliseconds <= 0)
        {
            return;
        }

        double exponent =
            elapsedMilliseconds / dampingHalfTimeMilliseconds;
        CurrentRate = TargetRate
                      + (CurrentRate - TargetRate)
                      * Math.Pow(0.5, exponent);
    }

    /// <summary>
    /// Advances the adaptive controller by chart time rather than wall time.
    /// This keeps replay simulation independent from the viewer's transport
    /// speed and makes a seek equivalent to uninterrupted replay playback.
    /// </summary>
    public void AdvanceByGameplayTime(double elapsedMilliseconds)
    {
        if (!double.IsFinite(elapsedMilliseconds)
            || elapsedMilliseconds <= 0)
        {
            return;
        }

        if (Math.Abs(CurrentRate - TargetRate) < 0.000000000001)
        {
            Update(elapsedMilliseconds / CurrentRate);
            return;
        }

        double lower = 0;
        double upper = elapsedMilliseconds / MinimumRate;
        double realElapsed = Math.Clamp(
            elapsedMilliseconds / CurrentRate,
            lower,
            upper);
        for (int iteration = 0; iteration < 12; iteration++)
        {
            double decayed = Math.Exp(-dampingRate * realElapsed);
            double integrated = TargetRate * realElapsed
                                + (CurrentRate - TargetRate)
                                  * (1 - decayed)
                                  / dampingRate;
            double error = integrated - elapsedMilliseconds;
            if (Math.Abs(error)
                <= Math.Max(1, elapsedMilliseconds) * 0.000000000001)
            {
                break;
            }

            if (integrated < elapsedMilliseconds)
                lower = realElapsed;
            else
                upper = realElapsed;

            double instantaneousRate =
                TargetRate + (CurrentRate - TargetRate) * decayed;
            double next = realElapsed
                          - error / instantaneousRate;
            realElapsed = next > lower && next < upper
                ? next
                : (lower + upper) / 2;
        }

        Update(realElapsed);
    }
}
