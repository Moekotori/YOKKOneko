using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Dans;

public readonly record struct DanSongMark(int StartMs, int EndMs, double Accuracy, string? PassKey);

public readonly record struct DanSongBest(double Accuracy, bool Passed)
{
    internal DanSongBest Include(double accuracy, bool passed) => accuracy is >= 0 and <= 1
        ? new(Math.Max(Accuracy, accuracy), Passed || passed) : this;
}

// Song records are display-only. Course progress still depends exclusively on DanClear.
public static class DanSongHistory
{
    private static readonly DanSongBest Empty = new(-1, false);

    // Keep the breakdown on its parent score so deleting it also removes its song records.
    public static DanSongMark[]? Capture(Judgement judge, DanAttempt? attempt)
    {
        if (judge.Failed || judge.Result.Count != judge.Total || judge.Analysis?.DanSongs is not { } parts ||
            attempt?.Challenge.Rules.Independent == true) return null;
        var marks = new DanSongMark[parts.Songs.Length];
        for (int i = 0; i < marks.Length; ++i)
        {
            var song = parts.Songs[i];
            var result = parts.Scores[i];
            double accuracy = result.Judged > 0 ? result.Accuracy : -1;
            string? pass = null;
            if (attempt is { Disqualified: false, Challenge: var challenge } &&
                (challenge.Rules.Sequential ? attempt.StageCleared(judge) :
                    accuracy >= challenge.Rules.ClearAccuracy(challenge.Prerequisite)))
                pass = challenge.Rules.ClearKey;
            marks[i] = new(song.StartMs, song.EndMs, accuracy, pass);
        }
        return marks;
    }

    // A single-song practice has no LocalScore and must never appear in the full chart ranking.
    public static bool RecordPractice(SongHistory history, IndexedChart chart, RoundPlan plan, Judgement judge)
    {
        if (plan is not { Practice.Loop: false, Dan: { Songs: [var song] } challenge } ||
            judge.Failed || judge.Result.Count != judge.Total || judge.Result.Judged == 0) return false;
        var rules = challenge.Rules;
        string key = PracticeKey(SongHistory.Identity(chart), song, rules.ClearKey);
        var old = history.Shelves.DanPractice.GetValueOrDefault(key, Empty);
        double accuracy = judge.Result.Accuracy;
        var next = old.Include(accuracy, !rules.SeparateFiles && accuracy >= rules.ClearAccuracy(challenge.Prerequisite));
        return next != old && history.SaveDanPractice(key, next);
    }

    private static string PracticeKey(string identity, DanSong song, string rules) =>
        FormattableString.Invariant($"{identity}/{song.StartMs}/{song.EndMs}/{rules}");

    public static DanSongBest[] Read(DanDirectory directory, SongHistory history, DanEntry entry, DanStanding standing)
    {
        var best = new DanSongBest[entry.Songs.Length];
        var rules = entry.Rules;
        string key = rules.ClearKey;
        string? halo = rules.MalodyV3 && !rules.Halo ? rules.WithHalo(true).ClearKey : null;
        var practice = history.Shelves.DanPractice;
        string identity = "";
        LocalScore[] scores = [];
        for (int i = 0; i < best.Length; ++i)
        {
            if (i == 0 || rules.SeparateFiles)
            {
                identity = SongHistory.Identity(directory.Charts[entry.Tracks[entry.TrackSlot(i)].Index]);
                scores = history.Snapshot(identity);
            }
            var song = entry.Songs[i];
            var row = rules.Independent ? Empty.Include(standing.Best[i], true) : Empty;
            if (practice.TryGetValue(PracticeKey(identity, song, key), out var local))
                row = row.Include(local.Accuracy, local.Passed);
            if (halo != null && practice.TryGetValue(PracticeKey(identity, song, halo), out var harder))
                row = row.Include(harder.Accuracy, harder.Passed);
            int slot = rules.SeparateFiles ? 0 : i;
            foreach (var score in scores)
            {
                if (rules.SeparateFiles)
                    row = row.Include(score.Accuracy, false);
                // A legacy marathon total cannot stand in for any of its songs.
                if (rules.Independent || score.DanSongs is not { } marks || slot >= marks.Length) continue;
                var mark = marks[slot];
                if (mark.StartMs == song.StartMs && mark.EndMs == song.EndMs)
                    row = row.Include(mark.Accuracy, mark.PassKey == key || halo != null && mark.PassKey == halo);
            }
            best[i] = row;
        }
        return best;
    }
}
