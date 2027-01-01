using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

public static class ChartRampTimes
{
    // Integrate a common playback clock across heads AND releases. Dividing
    // absolute times by a varying speed can reverse the order of events.
    public static Dictionary<int, int> Build(PlayChart chart, ManiaModSet mods, CancellationToken token)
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
