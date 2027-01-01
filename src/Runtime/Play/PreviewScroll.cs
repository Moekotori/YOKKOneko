using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// The preview has no judge. Reconstruct its held and upcoming ranges at any
// audio position, including backward seeks and taps nested inside a long note.
public sealed class PreviewScroll
{
    private readonly PlayChart chart;
    private readonly ScrollView view;
    private readonly double[][]? releases;
    private double now;
    public int Keys => chart.Keys;

    public PreviewScroll(PlayChart chart, bool constant)
    {
        this.chart = chart;
        view = new(chart, constant);
        if (!chart.HasStacks) return;
        releases = new double[chart.Keys][];
        for (int lane = 0; lane < chart.Keys; lane++)
        {
            var notes = chart.Lane(lane);
            var last = releases[lane] = new double[notes.Length];
            for (int i = 0; i < notes.Length; i++)
                last[i] = i == 0 ? view.EndTime(notes[i]) : Math.Max(last[i - 1], view.EndTime(notes[i]));
        }
    }

    public void BeginFrame(double ms, double pixelsPerMs, double min, double max)
    {
        now = ms;
        view.BeginFrame(ms, pixelsPerMs, min, max);
    }

    public ReadOnlySpan<float> VisibleBars() => view.VisibleBars();

    public ReadOnlySpan<int> VisibleNotes(int lane, out double sinceRelease)
    {
        var notes = chart.Lane(lane);
        int first = 0, next = notes.Length;
        while (first < next)
        {
            int mid = (first + next) / 2;
            if (view.StartTime(notes[mid]) <= now) first = mid + 1;
            else next = mid;
        }
        var last = releases?[lane];
        sinceRelease = next == 0 ? double.PositiveInfinity : now - (last?[next - 1] ?? view.EndTime(notes[next - 1]));
        if (sinceRelease < 0)
        {
            first--;
            if (last != null)
            {
                int lo = 0;
                while (lo < first)
                {
                    int mid = (lo + first) / 2;
                    if (last[mid] <= now) lo = mid + 1;
                    else first = mid;
                }
            }
        }
        return view.VisibleNotes(lane, first, next);
    }

    public NotePlacement Project(int lane, int index, out bool hold)
    {
        ref readonly var note = ref chart.Lane(lane)[index];
        hold = note.IsHold;
        return view.Project(lane, index, hold && view.StartTime(note) <= now);
    }
}
