using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

// Inclusive note bounds. The rest after this song is narrower than the empty
// interval so a late release or an early hit cannot turn into a legal pause.
public sealed record DanSong(int StartMs, int EndMs, int Notes, int Holds, ChartBreak Rest,
    string Title = "", string Skill = "");

public static class DanSegments
{
    public const int Limit = 32;
    private readonly record struct Gap(int End, int Next, int Notes, int Holds, ChartBreak Rest, int Weight);

    // Merge the already sorted lanes. A gap begins only after ALL active tails.
    // Even a correctly authored break can occur inside a song. Prefer the
    // strongest separated gaps when a course has a published track count.
    public static DanSong[] Find(PlayChart chart, int expected = 0, CancellationToken token = default)
    {
        if (expected == 1) return [new(chart.StartMs, chart.EndMs, chart.Count, chart.NormalHolds, default)];
        var breaks = chart.Breaks.OrderBy(b => b.StartMs).ToArray();
        int cursor = 0, end = chart.StartMs, notes = 0, holds = 0;
        List<Gap> candidates = [];
        Span<int> heads = stackalloc int[chart.Keys];
        heads.Clear();
        while (notes < chart.Count)
        {
            if ((notes & 1023) == 0) token.ThrowIfCancellationRequested();
            int lane = -1, next = int.MaxValue;
            for (int i = 0; i < heads.Length; ++i)
            {
                var column = chart.Lane(i);
                if (heads[i] < column.Length && column[heads[i]].StartMs < next)
                {
                    next = column[heads[i]].StartMs;
                    lane = i;
                }
            }
            int gap = next - end;
            if (notes > 0 && gap >= 1500)
            {
                while (cursor < breaks.Length && breaks[cursor].StartMs < end - 50) cursor++;
                ChartBreak rest = default;
                for (int j = cursor; j < breaks.Length && breaks[j].StartMs < next; j++)
                {
                    var b = breaks[j];
                    if (b.EndMs > next + 50 || b.EndMs - b.StartMs < 700) continue;
                    rest = new(Math.Max(b.StartMs, end + 180), Math.Min(b.EndMs, next - 180));
                    break;
                }
                bool authored = rest != default;
                if (authored || gap >= (expected > 1 ? 2400 : 5000))
                {
                    if (!authored) rest = new(end + 250, next - 250);
                    candidates.Add(new(end, next, notes, holds, rest, gap + (authored ? 1800 : 0)));
                }
            }
            var note = chart.Lane(lane)[heads[lane]++];
            end = Math.Max(end, note.EndMs);
            if (note.IsHold) holds++;
            notes++;
        }

        List<Gap> selected = [];
        int spacing = Math.Min(25000, (end - chart.StartMs) / Math.Max(12, expected * 3));
        int count = Math.Clamp(expected > 0 ? expected : Limit, 1, Limit);
        foreach (var gap in candidates.OrderByDescending(g => g.Weight))
        {
            if (selected.Count == count - 1) break;
            if (gap.End - chart.StartMs < spacing || end - gap.Next < spacing) continue;
            if (selected.Any(g => gap.Next <= g.End ? g.End - gap.Next < spacing : gap.End - g.Next < spacing)) continue;
            selected.Add(gap);
        }
        selected.Sort((a,b) => a.Next.CompareTo(b.Next));
        var songs = new DanSong[selected.Count + 1];
        int first = chart.StartMs, before = 0, longNotes = 0;
        for (int i = 0; i < selected.Count; ++i)
        {
            var gap = selected[i];
            songs[i] = new(first, gap.End, gap.Notes - before, gap.Holds - longNotes, gap.Rest);
            first = gap.Next;
            before = gap.Notes;
            longNotes = gap.Holds;
        }
        songs[^1] = new(first, end, notes - before, holds - longNotes, default);
        return songs;
    }
}
