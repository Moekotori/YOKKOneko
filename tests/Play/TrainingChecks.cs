using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class TrainingChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Training: " + message);
    }

    public static async Task Run()
    {
        Speeds();
        Overview();
        Presses();
        await ReplayMarks();
        Misses();
        await Review();
        Console.WriteLine("Target BPM, LN profile, overview, replay presses, ceiling and miss practice passed");
    }

    private static void Speeds()
    {
        var selection = new ModSelection();
        selection.Toggle("mirror");
        foreach (var (source, target) in new[] { (170, 180), (199, 200), (200, 199), (100, 10), (100, 300), (120, 120) })
        {
            Check(selection.SetTargetBpm(source, target), "target refused");
            var loaded = new ModSelection();
            Check(loaded.Load(selection.Save()) && Math.Abs(loaded.Active.PlaybackRate * source - target) < 1e-8
                && loaded.Active.Contains(ManiaModId.Mirror) && loaded.Active.Fingerprint == selection.Active.Fingerprint,
                $"rate round trip {source} -> {target}, got {loaded.Active.PlaybackRate}");
        }
        Check(!selection.SetTargetBpm(0, 100) && !selection.SetTargetBpm(100, 305) &&
            !selection.SetTargetBpm(100, double.NaN) && selection.Active.PlaybackRate == 1, "out of range");
        selection.Toggle("wind-down");
        Check(!selection.SetTargetBpm(200, 190) && selection.Active.HasDynamicRate, "dynamic rate retained");
    }

    private static void Overview()
    {
        var chart = new PlayChart(4, [new(0, 100, 600), new(3, 300, 600), new(1, 600, 1100), new(0, 1200, 1200)]);
        var view = ChartOverview.Build(chart);
        var h = view.Holds;
        Check(h is { Count: 3, Keys: 4, Ratio: .75, PeakHeld: 2, PeakRelease: 2, P90Ms: 500,
            BusyMs: 300, ReleaseMs: 600, ReleasesPerSecond: 3, Alternations: 2, AlternateMs: 600 }
            && Math.Abs(h.Overlap - .3) < 1e-8, "LN overlap and release boundary " + h);
        Check(view.Columns == 4 && view.Cells.Length == 4 * 4 * view.Rows &&
            view.Cells.Count(v => v == ChartOverview.Head) == 4 && view.Cells.Count(v => v == ChartOverview.End) == 3 &&
            view.Cells[^4] == ChartOverview.Head && view.Cells.Contains(ChartOverview.Body), "full range including final row");
        var middle = new PlayChart(7, [new(0, 0, 200), new(3, 200, 900), new(2, 300, 800), new(6, 300, 800), new(5, 500, 900)]);
        Check(HoldProfile.Measure(middle).Alternations == 0, "middle and two-sided starts");
        var longChart = ChartOverview.Build(new PlayChart(7, [new(6, 3_000_000, 3_000_000)]));
        Check(longChart.Cells.Length <= 80_000 && longChart.Holds.Count == 0, "bounded overview");
    }

    private static void Presses()
    {
        var chart = new PlayChart(4, [new(0, 100, 900), new(1, 1200, 1200)],
            new ChartTiming([new(0, 500), new(250, -50), new(500, 400)])) { ReplayOffsetMs = 25 };
        PlayInput[] edges = [new(75.25, 0, true), new(150, 0, true), new(225, 0, false),
            new(300, 0, true), new(300, 2, true), new(875, 0, false)];
        var replay = new PlayReplay(ChartFormat.OsuMania, "test", "", 4, JudgementProfile.Default, ManiaModSet.Empty, edges);
        var presses = new ReplayPresses(chart, replay);
        Check(presses.Between(0, 0, 1200) is [{ Down: 100.25, Up: 250 }, { Down: 325, Up: 900 }] &&
            presses.Between(0, 260, 320).IsEmpty && presses.Between(0, 400, 410).Length == 1,
            "offset, span crossing, repeated down, regrip");
        Check(presses.Between(2, 0, 1200) is [{ Down: 325, Up: 1200, Released: false }], "unmatched down on empty lane");
        var local = new PlayReplay(ChartFormat.OsuMania, "test", "", 4, JudgementProfile.Default, ManiaModSet.Empty,
            [new(300, 0, false) { RegripCode = 6 }, new(400, 0, false) { RegripCode = 1 }], local: true);
        var regrip = new ReplayPresses(chart, local);
        Check(regrip.Between(0, 0, 500) is [{ Down: 300, Up: 400 }] &&
            regrip.Between(2, 0, 500) is [{ Down: 300, Up: 400 }], "local regrip carries its own chart time");
        var sv = new ScrollView(chart, false);
        sv.BeginFrame(350, .8, -1000, 1000);
        Check(sv.ProjectSpan(100, 900, 0) == sv.Project(0, 0, false), "projection parity across SV");
    }

    private static async Task ReplayMarks()
    {
        var timing = new ChartTiming([], [new ScrollTrack(1, []), new ScrollTrack(-1, [])]);
        var chart = new PlayChart(7, [new(3, 500, 900) { ScrollGroup = 1 }, new(4, 500, 500), new(2, 1200, 1200)],
            timing) { ReplayOffsetMs = 25 };
        var replay = new PlayReplay(ChartFormat.OsuMania, "marks", "", 7, JudgementProfile.Preset(JudgeStyle.OsuLazer),
            ManiaModSet.Empty, [new(462.25, 3, true), new(480, 4, true), new(510, 4, false), new(883, 3, false)]);
        await using var audio = new AudioSession(new Clock());
        var play = new PlaySession(chart, audio, new("marks", 0, "", 48000, 0), replay: replay);
        var marks = play.ReplayOffsets!;
        Check(marks.Count == 3 && marks.Between(3, 500, 900) is
              [{ TargetMs: 500, ErrorMs: -12.75f, ScrollGroup: 1, Tail: false },
               { TargetMs: 900, ErrorMs: 8, ScrollGroup: 1, Tail: true }], "middle fractional head and timed release");
        Check(marks.Between(4, 500, 500) is [{ ErrorMs: 5 }] && marks.Between(2, 0, 1800).IsEmpty &&
            marks.Between(3, 501, 899).IsEmpty, "chord, automatic miss excluded, closed range");
        var study = new ReplayStudy(chart, replay);
        int score = study.Evaluate(replay.Profile, 0).Score;
        Check(study.Mistakes(score, default) is [{ FirstMs: 1200, LastMs: 1200, Count: 1 }] &&
            study.Mistakes(score + 1, default) == null, "miss overlay includes timeout only on a matching recording");
    }

    private static void Misses()
    {
        var chart = new PlayChart(4, [new(0, 100, 100), new(1, 900, 900), new(0, 3000, 3000), new(2, 5000, 5000)]);
        var judge = new Judgement(chart) { Misses = new(chart.EndMs), ContinueAfterFailure = true };
        Check(judge.MaximumAccuracy == 1, "start ceiling");
        judge.Advance(700);
        Check(judge.MaximumAccuracy == .75 && judge.Result.Accuracy == 0, "remaining notes are perfect");
        judge.Advance(4000);
        judge.Apply(new(5000, 2, true));
        Check(judge.Misses.Sections() is [{ FirstMs: 100, LastMs: 900, Count: 2 }, { FirstMs: 3000, Count: 1 }]
            && judge.MaximumAccuracy == judge.Result.Accuracy, "clusters follow targets, not miss deadline");
    }

    private static async Task Review()
    {
        var chart = new PlayChart(4, [new(0, 100, 100), new(1, 4500, 4500), new(2, 5100, 5100), new(0, 9400, 9400)]);
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var mods = new ModSelection();
        mods.Toggle("mirror");
        mods.SetTargetBpm(170, 180);
        var play = new PlaySession(chart, audio, new("demo", 0, "", 48000, 0), mods.Active);
        await play.StartAsync(false, default);
        play.Tick(clock.At(100), 1000, 3, true);
        play.Tick(clock.At(150), 1000, 3, false);
        play.Tick(clock.At(5800), 1000);
        await play.StopAsync();
        var part = play.Judge.Misses!.Sections().Single();
        var original = play.Judge.Timings!.Offsets!.Points[0];
        Check(part is { Count: 2, FirstMs: 4500, LastMs: 5100 }, "actual session miss capture");
        await play.ReviewSectionAsync(ChartFormat.OsuMania, "demo", part, false, default);
        Check(play.ReviewTarget == part && !play.CanRecord && play.ReplayPresses!.Between(3, 0, 1000).Length == 1 &&
            play.ReplayOffsets!.Between(3, 100, 100) is [var hit] && hit == original &&
            clock.Request?.StartMilliseconds == 1500 && play.Judge.Result.Perfect == 1, "3s rewind and prefix replay");
        await play.StopAsync();
        await play.ReviewSectionAsync(ChartFormat.OsuMania, "demo", part, true, default);
        Check(!play.CanRecord && !play.HasRecordedInput && play.ReplayPresses == null && play.ReplayOffsets == null && play.Recording == null &&
            play.Plan.Practice is { StartMs: 1500, EndMs: 7601, Loop: true } && play.Chart.Count == 2 &&
            play.Chart.Lane(2)[0].StartMs == 4500 && Math.Abs(clock.PlaybackRate * 170 - 180) < 1e-8,
            "practice reuses original layout and speed, no ranked record");
        await play.StopAsync();

        var watched = new PlayReplay(ChartFormat.OsuMania, "demo", "", 4, JudgementProfile.Default,
            mods.Active, [new(100, 3, true), new(180, 3, false)], local: true);
        var external = new PlaySession(chart, audio, new("demo", 0, "", 48000, 0),
            replay: watched, plan: new() { RecordedOffset = 128 });
        await external.StartAsync(false, default);
        await external.StopAsync();
        await external.ReviewSectionAsync(ChartFormat.OsuMania, "demo", part, true, default, new(4, 10, -2, 3));
        Check(external.Plan.OffsetMs == 12 && external.Plan.RecordedOffset == null && !external.HasRecordedInput,
            "switch to current player calibration");
        await external.StopAsync();
        external.SetOffsets(4, 12, -2, 3);
        Check(external.Plan.OffsetMs == 14, "practice retuning");
    }
}
