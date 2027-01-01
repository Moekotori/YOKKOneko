using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// osu!mania strain model. Times in this calculation are playback milliseconds.
internal static class ManiaStars
{
    public static double Calculate(List<Note> notes, PlayChart chart, ManiaModSet mods, CancellationToken token,
        bool headsOnly = false, TimedManiaStars? prefixes = null)
    {
        if (notes.Count < 2) return 0;
        var columns = new (double start, double end, double strain)[chart.Keys];
        var peaks = new List<double>();
        double overall = 1, individual = 0, peak = 0, boundary = 0;
        double rate = mods.PlaybackRate;
        double previous = notes[0].StartMs / rate;
        for (int i = 1; i < notes.Count; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            var note = notes[i];
            if (mods.HasTimeRamp) rate = mods.PlaybackRateAt((notes[i-1].StartMs + (double)note.StartMs) / 2, chart.StartMs, chart.EndMs);
            double dt = (note.StartMs - (double)notes[i-1].StartMs) / rate;
            double t = previous + dt, end = headsOnly ? t : t + (note.EndMs - note.StartMs) / rate;
            if (i == 1) boundary = 400 * Math.Ceiling(t / 400);
            while (t > boundary)
            {
                if (peak > 0)
                {
                    if (prefixes == null) peaks.Add(peak);
                    else prefixes.CompleteSection(peak);
                }
                double elapsed = (boundary - previous) / 1000;
                peak = individual * Math.Pow(.125, elapsed) + overall * Math.Pow(.30, elapsed);
                boundary = peak < 1e-12 ? 400 * Math.Ceiling(t / 400) : boundary + 400;
            }
            double factor = 1, gap = end - t;
            bool overlap = false;
            foreach (var other in columns)
            {
                if (other.strain == 0) continue;
                gap = Math.Min(gap, Math.Abs(end - other.end));
                if (other.start >= t - 1) continue;
                if (other.end > end + 1) factor = 1.25;
                if (other.end > t + 1 && other.end < end - 1) overlap = true;
            }
            ref var lane = ref columns[note.Lane];
            double strain = 2 * factor + (lane.strain == 0 ? 0 : lane.strain * Math.Pow(.125, (t - lane.start) / 1000));
            lane = (t, end, strain);
            individual = dt <= 1 ? Math.Max(individual, strain) : strain;
            double bonus = overlap ? 1 / (1 + Math.Exp(.27 * (30 - gap))) : 0;
            overall = overall * Math.Pow(.30, dt / 1000) + factor * (1 + bonus);
            peak = Math.Max(peak, individual + overall);
            prefixes?.Record(i, peak);
            previous = t;
        }
        if (prefixes != null) return prefixes.Last;
        peaks.Add(peak);
        peaks.Sort();
        double result = 0;
        foreach (double value in peaks) result = value + TimedManiaStars.Weight * result;
        return result * TimedManiaStars.Scale;
    }
}
