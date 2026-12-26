using System.Runtime.InteropServices;
using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public enum StarAlgorithm { Sunny, Neko }

// The actual algorithm travels with the value, including a Neko fallback.
public readonly record struct ChartDifficulty(double Stars, double Density, double Jacks, double Chords,
    double Holds, double PeakNps)
{
    public StarAlgorithm Algorithm { get; init; }

    public static ChartDifficulty Calculate(PlayChart chart, ManiaModSet mods, CancellationToken token = default,
        StarAlgorithm algorithm = StarAlgorithm.Sunny)
        => Calculate(chart, mods, token, algorithm, null);

    // Only selection needs the row stream. Share the sort and playback clock with the star estimate.
    public static (ChartDifficulty Difficulty, PatternRows Rows) Analyze(PlayChart chart, ManiaModSet mods,
        CancellationToken token = default, StarAlgorithm algorithm = StarAlgorithm.Sunny)
    {
        var rows = new PatternRows(chart, mods);
        return (Calculate(chart, mods, token, algorithm, rows), rows);
    }

    private static ChartDifficulty Calculate(PlayChart chart, ManiaModSet mods, CancellationToken token,
        StarAlgorithm algorithm, PatternRows? rows)
    {
        token.ThrowIfCancellationRequested();
        var summary = Summarize(chart, mods, token, rows);
        return algorithm == StarAlgorithm.Sunny && SunnyStars.Calculate(chart, mods, token) is double stars
            ? summary with { Stars = stars, Algorithm = StarAlgorithm.Sunny }
            : summary with { Algorithm = StarAlgorithm.Neko };
    }

    // The legacy 400 ms strain estimate also supplies the pattern breakdown.
    private static ChartDifficulty Summarize(PlayChart chart, ManiaModSet mods, CancellationToken token,
        PatternRows? rows)
    {
        var events = new List<Note>(chart.Count);
        for (int i = 0; i < chart.Keys; i++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var note in chart.Lane(i))
                if (note.Kind != NoteKind.Mine) events.Add(note);
        }
        if (events.Count == 0) return default;
        events.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
        var peaks = new List<double>();
        var last = new double[chart.Keys];
        var hold = new int[chart.Keys];
        Array.Fill(last, double.NegativeInfinity);
        Array.Fill(hold, int.MinValue);
        int source = chart.StartMs;
        double clock = 0, strain = 0, peak = 0, section = 0, repeated = 0, chords = 0, holds = 0;
        var recent = new Queue<double>();
        int maxNps = 0;
        double fixedRate = mods.PlaybackRate;
        for (int n = 0; n < events.Count;)
        {
            token.ThrowIfCancellationRequested();
            int first = n, at = events[n].StartMs;
            double rate = mods.HasTimeRamp ? mods.PlaybackRateAt((at + source) * .5, chart.StartMs, chart.EndMs) : fixedRate;
            double gap = (at - source) / rate;
            clock += gap;
            source = at;
            if (clock >= section + 400)
            {
                if (peak > 0) peaks.Add(peak);
                section = Math.Floor(clock / 400) * 400;
                peak = 0;
            }
            int held = 0;
            foreach (int end in hold) if (end > at) held++;
            double load = 0;
            int width = 0, mask = 0;
            do
            {
                var note = events[n++];
                int lane = note.Lane;
                if ((mask & (1 << lane)) != 0)
                {
                    hold[lane] = Math.Max(hold[lane], note.EndMs);
                    continue;
                }
                mask |= 1 << lane;
                width++;
                double jack = Math.Clamp((230 - (clock - last[lane])) / 155, 0, 1.5);
                last[lane] = clock;
                repeated += jack;
                hold[lane] = note.EndMs;
                if (note.IsHold) holds++;
                load += 1 + jack * .78 + (note.IsHold ? .26 : 0);
                recent.Enqueue(clock);
            } while (n < events.Count && events[n].StartMs == at);
            rows?.Add(CollectionsMarshal.AsSpan(events)[first..n], mods.HasTimeRamp ? clock : at);
            while (recent.Count > 0 && recent.Peek() <= clock - 1000) recent.Dequeue();
            maxNps = Math.Max(maxNps, recent.Count);
            chords += Math.Max(0, width - 1);
            strain = strain * Math.Exp(-gap / 480) + load * (1 + held * .08 + (width - 1) * .045);
            peak = Math.Max(peak, strain);
        }
        peaks.Add(peak);
        peaks.Sort((a, b) => b.CompareTo(a));
        double weighted = 0, factor = 1, total = 0;
        foreach (double value in peaks)
        {
            weighted += value * factor;
            total += factor;
            factor *= .945;
        }
        double stars = Math.Pow(weighted / total, .82) * .84 * (.7 + .3 * Math.Min(1, events.Count / 150d));
        return new(Math.Round(stars, 2), events.Count * 1000d / Math.Max(1000, clock),
            repeated / events.Count, chords / events.Count, holds / events.Count, maxNps);
    }
}
