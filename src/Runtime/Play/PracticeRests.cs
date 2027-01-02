using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Feed the same chronological stream as the preview density. Only gaps
// bounded by playable notes qualify, never the audio intro or outro.
internal sealed class PracticeRests(ChartBreak[] markers)
{
    private const int MinimumGapMs = 2000;
    private const int Limit = 512;
    private readonly ChartBreak[] authored = markers.Length < 2 ? markers : markers.OrderBy(b => b.StartMs).ToArray();
    private readonly List<ChartBreak> rests = [];
    private int cursor;
    private int tail = int.MinValue;

    public void Observe(int startMs, int endMs)
    {
        if (rests.Count == Limit) return;
        if (tail != int.MinValue && startMs > tail)
        {
            // A tap at the previous millisecond belongs to the preceding section.
            int first = Math.Max(0, tail + 1);
            while (cursor < authored.Length && authored[cursor].StartMs < tail) cursor++;
            bool marked = false;
            while (cursor < authored.Length && authored[cursor].StartMs < startMs)
            {
                var marker = authored[cursor++];
                int from = Math.Max(first, marker.StartMs);
                if (marker.EndMs <= from || marker.EndMs > startMs) continue;
                rests.Add(new(from, marker.EndMs));
                marked = true;
                break;
            }
            if (!marked && startMs - Math.Max(0, tail) >= MinimumGapMs)
                rests.Add(new(first, startMs));
        }
        tail = Math.Max(tail, endMs);
    }

    public ChartBreak[] Finish() => rests.ToArray();
}
