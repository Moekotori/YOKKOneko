using System.Runtime.InteropServices;
using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// These IDs are persisted. Neko is retained only to identify historical scores.
public enum StarAlgorithm { Sunny = 0, Neko = 1, Osu = 2, Etterna = 3 }

public delegate float[]? MsdCalculator(PatternRows input, CancellationToken token);

// The actual algorithm travels with the value, including a Sunny fallback.
public readonly record struct ChartDifficulty(double Stars, double Density, double Jacks, double Chords,
    double Holds, double PeakNps)
{
    public StarAlgorithm Algorithm { get; init; }
    public static StarAlgorithm Select(StarAlgorithm value) =>
        value is StarAlgorithm.Sunny or StarAlgorithm.Etterna ? value : StarAlgorithm.Osu;

    public static string Name(StarAlgorithm value) => value switch
    {
        StarAlgorithm.Osu => "osu!mania",
        StarAlgorithm.Neko => "YOKKO",
        StarAlgorithm.Etterna => "Etterna MSD",
        _ => value.ToString()
    };

    public static ChartDifficulty Calculate(PlayChart chart, ManiaModSet mods, CancellationToken token = default,
        StarAlgorithm algorithm = StarAlgorithm.Sunny, MsdCalculator? calculator = null)
        => algorithm == StarAlgorithm.Etterna
            ? Analyze(chart, mods, token, algorithm, calculator).Difficulty
            : Rate(chart, mods, token, algorithm, null);

    // The radar and the Etterna rating use one set of rows and one calculator call.
    public static (ChartDifficulty Difficulty, PatternRows Rows, ChartPattern Pattern) Analyze(
        PlayChart chart, ManiaModSet mods, CancellationToken token = default,
        StarAlgorithm algorithm = StarAlgorithm.Sunny, MsdCalculator? calculator = null)
    {
        var rows = new PatternRows(chart, mods);
        var difficulty = Rate(chart, mods, token, algorithm, rows);
        token.ThrowIfCancellationRequested();
        var pattern = ChartPattern.Estimate(rows, calculator?.Invoke(rows, token));
        if (algorithm == StarAlgorithm.Etterna)
        {
            // An unavailable MSD must not introduce a different scale into sorting or history.
            difficulty = difficulty with { Stars = Math.Round(pattern.Msd?[0] ?? 0, 2), Algorithm = algorithm };
        }
        return (difficulty, rows, pattern);
    }

    // Cached ratings, practice and history need the row stream without a new star calculation.
    public static (PatternRows Rows, ChartPattern Pattern) AnalyzePattern(PlayChart chart, ManiaModSet mods,
        CancellationToken token, MsdCalculator? calculator = null)
    {
        var rows = new PatternRows(chart, mods);
        if (!mods.HasTimeRamp && !chart.HasStacks)
            rows.ReadFixed(chart, token);
        else
            Summarize(chart, mods, token, rows, OrderedNotes(chart, token));
        token.ThrowIfCancellationRequested();
        return (rows, ChartPattern.Estimate(rows, calculator?.Invoke(rows, token)));
    }

    private static ChartDifficulty Rate(PlayChart chart, ManiaModSet mods, CancellationToken token,
        StarAlgorithm algorithm, PatternRows? rows)
    {
        token.ThrowIfCancellationRequested();
        var events = OrderedNotes(chart, token);
        double stars = 0;
        if (algorithm == StarAlgorithm.Sunny && SunnyStars.Calculate(chart, mods, token) is double sunny)
            stars = sunny;
        else if (algorithm != StarAlgorithm.Etterna)
        {
            algorithm = StarAlgorithm.Osu;
            stars = ManiaStars.Calculate(events, chart, mods, token);
        }
        // Summarize can compact the ordered notes for 7K after rating the full chart.
        return Summarize(chart, mods, token, rows, events) with { Stars = stars, Algorithm = algorithm };
    }

    internal static List<Note> OrderedNotes(PlayChart chart, CancellationToken token)
    {
        var events = new List<Note>(chart.Count - chart.MineCount);
        if (!chart.HasStacks)
        {
            var rows = new NoteRows(chart, stackalloc int[chart.Keys]);
            Span<Note> row = stackalloc Note[chart.Keys];
            while (rows.Read(row, token) is > 0 and var width)
                events.AddRange(row[..width]);
            return events;
        }
        // Preserve the existing tie order for simultaneous heads in one column.
        for (int i = 0; i < chart.Keys; i++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var note in chart.Lane(i))
                if (note.Kind != NoteKind.Mine) events.Add(note);
        }
        events.Sort((a, b) => a.StartMs != b.StartMs ? a.StartMs.CompareTo(b.StartMs) : a.Lane.CompareTo(b.Lane));
        return events;
    }

    private static ChartDifficulty Summarize(PlayChart chart, ManiaModSet mods, CancellationToken token,
        PatternRows? rows, List<Note> events)
    {
        if (events.Count == 0) return default;
        var last = new double[chart.Keys];
        Array.Fill(last, double.NegativeInfinity);
        int source = chart.StartMs;
        double clock = 0, repeated = 0, chords = 0, holds = 0;
        var recent = new Queue<double>();
        int maxNps = 0;
        double fixedRate = mods.PlaybackRate;
        for (int n = 0; n < events.Count;)
        {
            token.ThrowIfCancellationRequested();
            int first = n, at = events[n].StartMs;
            double rate = mods.HasTimeRamp ? mods.PlaybackRateAt((at + source) * .5, chart.StartMs, chart.EndMs) : fixedRate;
            clock += (at - source) / rate;
            source = at;
            int width = 0, mask = 0;
            do
            {
                var note = events[n++];
                int lane = note.Lane;
                if ((mask & (1 << lane)) != 0) continue;
                mask |= 1 << lane;
                width++;
                double jack = Math.Clamp((230 - (clock - last[lane])) / 155, 0, 1.5);
                last[lane] = clock;
                repeated += jack;
                if (note.IsHold) holds++;
                recent.Enqueue(clock);
            } while (n < events.Count && events[n].StartMs == at);
            rows?.Add(CollectionsMarshal.AsSpan(events)[first..n], mods.HasTimeRamp ? clock : at);
            while (recent.Count > 0 && recent.Peek() <= clock - 1000) recent.Dequeue();
            maxNps = Math.Max(maxNps, recent.Count);
            chords += Math.Max(0, width - 1);
        }
        var result = new ChartDifficulty(0, events.Count * 1000d / Math.Max(1000, clock),
            repeated / events.Count, chords / events.Count, holds / events.Count, maxNps);
        rows?.TakeOrderedNotes(events);
        return result;
    }
}
