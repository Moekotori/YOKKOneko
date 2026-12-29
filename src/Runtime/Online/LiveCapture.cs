using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Runtime.Online;

// At most one small projection per network update, never on an input callback.
public static class LiveCapture
{
    public static bool Supported([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] PlayFrame? frame) =>
        frame is { Chart.Keys: 4 or 7, HasRecordedInput: false, Range: null } &&
        double.IsFinite(frame.JudgementTimeMs);

    public static LiveFrame? Read(PlayFrame? frame)
    {
        if (!Supported(frame)) return null;
        int ms = (int)frame.JudgementTimeMs;
        var notes = new List<int>();
        for (int lane = 0; lane < frame.Chart.Keys; lane++)
        {
            var state = frame.Lane(lane);
            var column = frame.Chart.Lane(lane);
            int start = Math.Max(0, state.First - 14);
            for (int i = start; i < Math.Min(column.Length, start + 36); i++)
            {
                var n = column[i];
                if (n.StartMs > ms + frame.Rate * 2400) break;
                if (n.EndMs < ms - 850 * frame.Rate) continue;
                notes.Add(lane);
                notes.Add(n.StartMs);
                notes.Add(n.EndMs);
            }
        }
        var hits = new List<int>();
        for (int i = 0; i < Math.Min(frame.Keys.Count, 256); ++i)
        {
            var edge = frame.Keys.Recent(i);
            var age = (int)(frame.Keys.NowMs - edge.TimeMs);
            if (age > 1400) break;
            // Newest first. Negative values encode releases, including lane zero.
            hits.Add(edge.Down ? edge.Lane : ~edge.Lane);
            hits.Add(age);
        }
        return new(frame.Chart.Keys, ms, frame.Chart.EndMs, frame.Score, frame.Result.Accuracy,
            frame.Result.Combo, frame.Keys.DownMask, frame.Rate, notes.ToArray(), hits.ToArray());
    }
}
