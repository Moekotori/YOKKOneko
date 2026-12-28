using Godot.Collections;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Bridge;

internal static class DanReport
{
    public static Dictionary Rule(DanRules rules) => new()
    {
        ["family"] = rules.Family.ToString(), ["target"] = rules.Target / 100d, ["strict"] = rules.StrictTarget,
        ["pause"] = rules.Pause.ToString(), ["judge"] = rules.Profile.Label(),
        ["can_halo"] = rules.MalodyV3, ["halo"] = rules.Halo,
        ["required"] = rules.Required, ["easy"] = rules.Easy,
        ["master"] = rules.Master / 100d, ["independent"] = rules.Independent, ["sequential"] = rules.Sequential
    };

    public static Dictionary Song(DanSong song, int number) => new()
    {
        ["number"] = number, ["title"] = song.Title, ["skill"] = song.Skill,
        ["start"] = song.StartMs, ["end"] = song.EndMs, ["notes"] = song.Notes
    };

    public static Array<Dictionary> Songs(DanSongScores breakdown, int track = 0, bool includeScores = true)
    {
        Array<Dictionary> songs = [];
        for (int i = 0; i < breakdown.Songs.Length; ++i)
        {
            var song = Song(breakdown.Songs[i], track == 0 ? i + 1 : track);
            if (includeScores)
            {
                var score = breakdown.Scores[i];
                song["accuracy"] = score.Judged == 0 ? -1 : score.Accuracy * 100;
                song["miss"] = score.Mistakes;
            }
            songs.Add(song);
        }
        return songs;
    }

    public static Dictionary Pack(DanAttempt attempt, Judgement? judge = null)
    {
        var course = attempt.Challenge;
        var result = Rule(course.Rules);
        result["name"] = course.Name;
        result["invalid"] = attempt.Disqualified;
        var songs = Songs(attempt.Breakdown, course.Track, includeScores: judge != null);
        result["songs"] = songs;
        if (course.Run is { } run)
        {
            result["stages"] = run.Total;
            result["gauge"] = (judge?.Health.Value ?? run.Gauge) * 100;
            if (judge != null)
            {
                for (int i = 0; i < run.Completed.Length; i++)
                {
                    var previous = run.Completed[i];
                    var row = Song(previous.Song, i + 1);
                    row["accuracy"] = previous.Result.Accuracy * 100;
                    row["miss"] = previous.Result.Mistakes;
                    songs.Insert(i, row);
                }
            }
        }
        if (judge != null)
        {
            bool clear = attempt.Passed(judge);
            result["verdict"] = attempt.Verdict(judge).ToString();
            result["passed"] = clear;
            int total = course.PassedOthers + (clear || course.PreviouslyPassed ? 1 : 0);
            result["count"] = total;
            result["completion"] = course.Rules.Completion(total).ToString();
        }
        return result;
    }
}
