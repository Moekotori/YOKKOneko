using StarRatingRebirth;
using YokkoNeko.Core.Mods;
using ManiaNote = StarRatingRebirth.Note;

namespace YokkoNeko.Core.Play;

// sunnyxxy / Star Rating Rebirth, 2025-04-15. Feed only the transformed
// playable chart. The calculator owns sorting, weighting and final scaling.
internal static class SunnyStars
{
    public static double? Calculate(PlayChart chart, ManiaModSet mods, CancellationToken token)
    {
        // The port supports up to ten columns and allocates dense arrays per
        // column and corner. Bound its working set for pathological charts.
        if (chart.Keys > 10 || (chart.Count - chart.MineCount + chart.NormalHolds) * chart.Keys > 240_000)
            return null;
        var data = new ManiaData
        {
            CS = chart.Keys,
            OD = mods.EffectiveOverallDifficulty(chart.OverallDifficulty),
            Notes = new(chart.Count - chart.MineCount)
        };
        var ramp = mods.HasTimeRamp ? RampTimes(chart, mods, token) : null;
        double rate = mods.PlaybackRate;
        int origin = Math.Min(0, chart.StartMs);
        // The reference floors both endpoints independently, including DT and HT.
        int Time(int ms) => ramp == null ? (int)Math.Floor((ms - origin) / rate) : ramp[ms];
        for (int lane = 0; lane < chart.Keys; lane++)
        {
            token.ThrowIfCancellationRequested();
            foreach (ref readonly var note in chart.Lane(lane))
            {
                if (note.Kind == NoteKind.Mine) continue;
                data.Notes.Add(new ManiaNote(lane, Time(note.StartMs), note.IsHold ? Time(note.EndMs) : -1));
            }
        }
        token.ThrowIfCancellationRequested();
        if (data.Notes.Count == 0) return null;
        double stars;
        try { stars = SRCalculator.Calculate(data); }
        catch (Exception e) when (e is ArgumentException or ArithmeticException or InvalidOperationException
            or IndexOutOfRangeException or InvalidDataException)
        {
            // An unsupported pattern must not prevent starting an otherwise playable chart.
            return null;
        }
        token.ThrowIfCancellationRequested();
        return double.IsFinite(stars) && stars >= 0 ? Math.Round(stars, 2) : null;
    }

    // Integrate a common playback clock across heads AND releases. Dividing
    // absolute times by a varying speed can reverse the order of events.
    private static Dictionary<int, int> RampTimes(PlayChart chart, ManiaModSet mods, CancellationToken token)
    {
        var times = new SortedSet<int>();
        for (int lane = 0; lane < chart.Keys; lane++)
            foreach (ref readonly var note in chart.Lane(lane))
                if (note.Kind != NoteKind.Mine)
                {
                    times.Add(note.StartMs);
                    if (note.IsHold) times.Add(note.EndMs);
                }
        var mapped = new Dictionary<int, int>(times.Count);
        int previous = chart.StartMs;
        double clock = Math.Max(0, previous) / mods.PlaybackRate;
        foreach (int time in times)
        {
            token.ThrowIfCancellationRequested();
            clock += (time - previous) / mods.PlaybackRateAt((time + previous) * .5, chart.StartMs, chart.EndMs);
            mapped.Add(time, (int)Math.Floor(clock));
            previous = time;
        }
        return mapped;
    }
}
