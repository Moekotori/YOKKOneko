using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Bounded overview in chart time. Opposite scroll, stops or extremely long
// holds never fold a passage back onto an unrelated part of the song.
public sealed record ChartOverview(int Keys, int DurationMs, int Columns, int Rows, byte[] Cells, HoldProfile Holds)
{
    public const byte Body = 1, End = 2, Head = 3, Mine = 4, Lift = 5;
    public static ChartOverview Build(PlayChart chart, CancellationToken token = default)
    {
        int duration = Math.Max(1, chart.EndMs);
        int columns = Math.Clamp((int)Math.Ceiling(duration / 12000d), 4, Math.Min(16, 104 / chart.Keys));
        const int rows = 768;
        int total = columns * rows;
        var cells = new byte[total * chart.Keys];
        int Bin(int ms) => Math.Clamp((int)((long)ms * total / duration), 0, total - 1);
        for (int lane = 0; lane < chart.Keys; lane++)
        {
            var notes = chart.Lane(lane);
            int through = -1;
            for (int i = 0; i < notes.Length; i++)
            {
                if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
                ref readonly var note = ref notes[i];
                int start = Bin(note.StartMs), end = Bin(note.EndMs);
                if (note.IsHold)
                {
                    for (int row = Math.Max(start + 1, through + 1); row < end; row++)
                        cells[row * chart.Keys + lane] = Body;
                    through = Math.Max(through, end);
                    ref byte tail = ref cells[end * chart.Keys + lane];
                    tail = Math.Max(tail, End);
                }
                cells[start * chart.Keys + lane] = note.Kind switch
                {
                    NoteKind.Mine => Mine, NoteKind.Lift => Lift, _ => Head
                };
            }
        }
        return new(chart.Keys, duration, columns, rows, cells, HoldProfile.Measure(chart, token));
    }
}
