using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

// The chart object's time selects the song, even if the player hits it early.
// Counting a song does not grant an attempt or change the active rules.
public sealed class DanSongScores(DanSong[] songs)
{
    private readonly Result[] scores = new Result[songs.Length];
    public ReadOnlySpan<DanSong> Songs => songs;
    public ReadOnlySpan<Result> Scores => scores;

    public int SongAt(double timeMs)
    {
        int low = 0, high = songs.Length;
        while (low + 1 < high)
        {
            int mid = (low + high) / 2;
            if (songs[mid].StartMs <= timeMs) low = mid;
            else high = mid;
        }
        return low;
    }

    internal void Record(int ms, Grade grade, JudgementRules rules, double error, bool mine)
    {
        int index = SongAt(ms);
        scores[index] = scores[index].Add(grade, rules, error, mine);
    }

    internal void Sustain(int headMs, bool held)
    {
        int index = SongAt(headMs);
        scores[index] = scores[index].Sustain(held);
    }

    internal void DropHold(double at)
    {
        int index = SongAt(at);
        scores[index] = scores[index].DropHold();
    }
}
