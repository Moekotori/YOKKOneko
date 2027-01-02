using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Dans;

// A slot can count once, even if the player clears the same song repeatedly.
// Missing downloads remain part of the published requirement.
public sealed record DanStanding(double[] Best, bool Prerequisite)
{
    public int Passed => Best.Count(value => value >= 0);
    public int Next => Math.Max(0, Array.FindIndex(Best, value => value < 0));
}

public sealed record DanLaunch(int Index, DanChallenge Challenge, PracticeRange? Practice);

public sealed class DanProgress(DanDirectory library, SongHistory history)
{
    private double Best(DanTrack song, DanRules rules)
    {
        string identity = SongHistory.Identity(library.Charts[song.Index]);
        string key = rules.ClearKey;
        string halo = rules.MalodyV3 && !rules.Halo ? rules.WithHalo(true).ClearKey : key;
        double best = -1;
        foreach (var score in history.Snapshot(identity))
            if (score.DanClear == key || score.DanClear == halo) best = Math.Max(best, score.Accuracy);
        return best;
    }

    public DanStanding Read(DanEntry course)
    {
        if (course.Rules.Sequential) return new([Best(course.Tracks[^1], course.Rules)], true);
        int previous = course.Rules.Element - 1;
        bool ready = previous <= 0 || library.Entries.Any(e => e.Rules.Family == DanFamily.Signicial &&
            e.Rules.Element == previous && Best(e.Tracks[0], e.Rules) >= 0);
        return new(course.Tracks.Select(t => Best(t, course.Rules)).ToArray(), ready);
    }

    public DanLaunch Start(DanEntry course, int selected, bool practice, ManiaModSet mods)
    {
        var songs = course.Songs;
        bool separate = course.Rules.Independent;
        if ((uint)selected >= songs.Length) throw new ArgumentOutOfRangeException(nameof(selected));
        if (course.Rules.Sequential)
            return BmsStage(course, practice ? selected : 0, mods,
                practice ? null : new(course.Tracks.Length, 1, []));
        int index = course.TrackSlot(selected);
        var current = course.Tracks[index];
        var standing = Read(course);
        int others = standing.Passed - (standing.Best[index] >= 0 ? 1 : 0);
        var challenge = new DanChallenge(course.Name, course.Rules, course.Rules.ResolveMods(mods),
            separate || practice ? [songs[selected]] : songs, others, standing.Prerequisite, separate ? current.Number : 0,
            standing.Best[index] >= 0);
        PracticeRange? range = null;
        if (practice)
        {
            // Keep a short lead-in and room for the final judgement, never an
            // adjoining song. Chart coordinates stay absolute for the music.
            int left = separate || selected == 0 ? 0 : songs[selected - 1].EndMs + 1;
            int right = separate || selected + 1 == songs.Length ? 86_400_001 : songs[selected + 1].StartMs;
            range = PracticeRange.SingleSong(left, Math.Min(right, songs[selected].EndMs + 850),
                songs[selected].StartMs, challenge.Mods.PlaybackRate);
        }
        return new(current.Index, challenge, range);
    }

    public DanLaunch? Next(DanEntry course, DanAttempt attempt, Judgement judge)
    {
        if (!course.Rules.Sequential || attempt.Challenge.Rules.ClearKey != course.Rules.ClearKey ||
            attempt.Challenge.Run?.Advance(attempt, judge) is not { } next ||
            next.Total != course.Tracks.Length) return null;
        return BmsStage(course, next.Stage - 1, attempt.Challenge.Mods, next);
    }

    private DanLaunch BmsStage(DanEntry course, int slot, ManiaModSet mods, BmsCourseRun? run)
    {
        int index = course.Tracks[slot].Index;
        var metadata = library.Charts[index].Metadata;
        var source = JudgementSource.From(metadata);
        var profile = JudgementConversion.Match(source.BmsStyle, source);
        var rules = course.Rules with
        {
            Style = profile.Style, BmsRank = profile.Level, BmsPercent = profile.BmsPercent
        };
        var song = course.Songs[slot];
        var challenge = new DanChallenge(course.Name, rules, rules.ResolveMods(mods), [song],
            Track: slot + 1, Run: run);
        return new(index, challenge, run == null ? PracticeRange.SingleSong(0, song.EndMs + 850, 0, 1) : null);
    }
}
