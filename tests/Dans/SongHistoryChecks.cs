using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;
using static Checks;

static class SongHistoryChecks
{
    public static async Task Run(DanDirectory directory, DanEntry course, string path, SongHistory history, PlayChart chart)
    {
        var progress = new DanProgress(directory, history);
        var file = directory.Charts[course.Tracks[0].Index];
        var key = SongHistory.Identity(file);
        DanSongBest[] Read(SongHistory source) =>
            DanSongHistory.Read(directory, source, course, new DanProgress(directory, source).Read(course));
        var legacy = new LocalScore(key, 970000, .97, 40, 1, "");
        history.Record(legacy);
        Check(Read(history).All(s => s.Accuracy == -1 && !s.Passed), "do not copy a legacy total to songs");

        var practice = progress.Start(course, 1, true, ManiaModSet.Empty);
        var plan = new RoundPlan(Practice: practice.Practice) { Dan = practice.Challenge };
        var single = practice.Practice!.Slice(chart);
        var judge = new Judgement(single, profile: course.Rules.Profile);
        Check(!DanSongHistory.RecordPractice(history, file, plan, judge), "ignore unfinished practice");
        Play(judge, single);
        Check(DanSongHistory.RecordPractice(history, file, plan, judge) && history.For(key).Count == 1 &&
            Read(history) is [{ Accuracy: -1 }, { Accuracy: 1, Passed: true }, { Accuracy: -1 }] &&
            progress.Read(course).Passed == 0, "practice only changes the selected song");

        var attempt = new DanAttempt(progress.Start(course, 0, false, ManiaModSet.Empty).Challenge);
        var full = new Judgement(chart, profile: course.Rules.Profile)
        {
            Analysis = new(chart.StartMs, chart.EndMs) { DanSongs = attempt.Breakdown }
        };
        Play(full, chart, skipLaneInFirst: true);
        var marks = DanSongHistory.Capture(full, attempt);
        Check(marks is [{ Accuracy: > 0 and < .93, PassKey: null }, { PassKey: not null }, { PassKey: not null }],
            "each song uses its own judgements");
        var score = legacy with { DanSongs = marks, Accuracy = full.Result.Accuracy };
        history.Record(score);
        await history.FlushAsync();
        var reopened = new SongHistory(path);
        Check(Read(reopened) is [{ Passed: false, Accuracy: > 0 and < .93 }, { Passed: true }, { Passed: true }],
            "song records survive reload");
        Check(await history.RemoveRecordAsync(file, score, null) &&
            Read(new SongHistory(path)) is [{ Accuracy: -1 }, { Passed: true }, { Accuracy: -1 }],
            "removing a full play preserves the separate practice PB");
    }

    private static void Play(Judgement judge, PlayChart chart, bool skipLaneInFirst = false)
    {
        var inputs = new List<PlayInput>();
        for (int lane = 0; lane < chart.Keys; ++lane)
            foreach (var note in chart.Lane(lane))
            {
                if (skipLaneInFirst && lane == 0 && note.StartMs < 10000) continue;
                inputs.Add(new(note.StartMs, lane, true));
                inputs.Add(new(note.EndMs + 10, lane, false));
            }
        foreach (var input in inputs.OrderBy(i => i.TimeMs)) judge.Apply(input);
        judge.Advance(chart.EndMs + 1000);
    }
}
