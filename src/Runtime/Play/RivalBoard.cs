namespace YokkoNeko.Runtime.Play;

public enum RivalKind { Player, Best, Last, Guest, BestAndLast }
public enum RivalIssue { None, Unreadable, Chart, Arrangement, Rate, Incomplete, Health, Failed }

public sealed record ScoreRival(RivalKind Kind, ScoreTimeline Timeline, string Name = "");

// Constructed once by the replay worker. The live player always occupies
// slot zero. A tie shares a rank and retains stable display order.
public sealed class RivalBoard
{
    public const int Capacity = 4;
    private readonly ScoreRival[] rivals;
    public int Count => rivals.Length + 1;
    public RivalIssue GuestIssue { get; }
    public ScoreRival this[int slot] => rivals[slot - 1];

    public RivalBoard(IEnumerable<ScoreRival> entries, RivalIssue guestIssue = RivalIssue.None)
    {
        rivals = entries.Take(Capacity - 1).ToArray();
        GuestIssue = guestIssue;
    }

    public readonly record struct Standing(int Slot, int Rank, int Score);

    public void Rank(double chartMs, int playerScore, Span<Standing> rows)
    {
        rows[0] = new(0, 1, playerScore);
        for (int slot = 1; slot < Count; slot++)
        {
            int points = this[slot].Timeline.At(chartMs);
            int index = slot;
            while (index > 0 && rows[index - 1].Score < points)
            {
                rows[index] = rows[index - 1];
                index--;
            }
            rows[index] = new(slot, 0, points);
        }
        for (int i = 0; i < Count; i++)
        {
            int rank = i != 0 && rows[i - 1].Score == rows[i].Score ? rows[i - 1].Rank : i + 1;
            rows[i] = rows[i] with { Rank = rank };
        }
    }
}
