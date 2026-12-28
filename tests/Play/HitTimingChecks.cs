using System.Diagnostics;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class HitTimingChecks
{
    private static void Check(bool pass, string what)
    {
        if (!pass) throw new Exception("Hit timings: " + what);
    }

    public static async Task Run()
    {
        CheckScale();
        var chart = new PlayChart(4, [new(0, 100, 100), new(1, 100, 500), new(0, 190, 190),
            new(2, 350, 350) { Kind = NoteKind.Mine }, new(3, 700, 700)]);
        var profile = JudgementProfile.Preset(JudgeStyle.OsuLazer);
        PlayInput[] edges = [new(87.5, 0, true), new(96, 0, false), new(100, 1, true),
            new(217, 0, true), new(230, 0, false), new(350, 2, true), new(370, 2, false),
            new(524, 1, false)];
        var track = new AudioEngineStartRequest("demo", 0, "", 48000, 0);
        await using var audio = new AudioSession(new Clock());
        await CheckRate(audio, track);
        var play = new PlaySession(chart, audio, track, profile: profile, plan: new(VisualMs: 450));
        await play.StartAsync(false, default);
        double zero = -play.PositionMs;
        long Stamp(double ms) => (long)Math.Round((zero + ms) * Stopwatch.Frequency / 1000);
        HitTiming[] hits;
        using (var driver = new RoundDriver(play, null, []))
        {
            foreach (var edge in edges) driver.Input(new(Stamp(edge.TimeMs), edge.Lane, edge.Down));
            driver.Update(Stamp(980));
            hits = driver.Frame.RecentTimings.ToArray();
            Check(hits is [
                { TimeMs: 87.5, ErrorMs: -12.5, Edge: TimingEdge.Press },
                { ErrorMs: 0, Edge: TimingEdge.Press },
                { ErrorMs: 27, Grade: Grade.Great },
                { ErrorMs: 24, Grade: Grade.Perfect, Edge: TimingEdge.Tail }
            ], "sub-frame chords, repeated lane, split release, visual offset and no mine or timeout markers");
            Check(play.Judge.Analysis!.Hits == 3, "releases must not affect calibration");
            var plot = play.Judge.Timings!.Offsets!;
            Check(plot.Count == 4 && plot.Points[0] is { TargetMs: 100, Lane: 0, ErrorMs: -12.5f } &&
                plot.Statistics(190, 100) is { Count: 3, Early: 1, Late: 1 } &&
                plot.Statistics(100, 500, 1, OffsetKind.Head) is { Count: 1, MeanMs: 0 } &&
                plot.Statistics(500, 500, 1, OffsetKind.Tail) is { Count: 1, MeanMs: 24 } &&
                plot.Statistics(300, 460).Count == 0, "inclusive target-time range, reversed drag, lane and release filters");
        }
        await play.StopAsync();
        await play.StartAsync(false, default);
        using (var retry = new RoundDriver(play, null, []))
            Check(retry.Frame.RecentTimings.IsEmpty, "retry clears hit history");
        await play.StopAsync();
        var replay = new PlayReplay(ChartFormat.OsuMania, "timing", "", 4, profile, play.Mods, edges, local: true);
        var watch = new PlaySession(chart, audio, track, replay: replay);
        foreach (int target in new[] { 600, 125, 600 })
        {
            await watch.SeekReplayAsync(target, default);
            using (var driver = new RoundDriver(watch, null, []))
                Check(driver.Frame.RecentTimings.SequenceEqual(hits.AsSpan(0, target == 125 ? 2 : 4)),
                    "seeking reconstructs only the recorded prefix");
            await watch.StopAsync();
        }

        var stable = new Judgement(chart, profile: JudgementProfile.Preset(JudgeStyle.OsuStable)) { Timings = new() };
        stable.Apply(new(94, 1, true));
        Check(stable.Result.Count == 0 && stable.Timings.Total == 1, "unscored LN head is shown immediately");
        var untimed = new Judgement(chart, profile: profile with { JudgeTails = false }) { Timings = new() };
        untimed.Apply(new(100, 1, true));
        untimed.Apply(new(500, 1, false));
        Check(untimed.Timings.Total == 1, "no synthetic tail on automatic completion");

        var special = new PlayChart(7, [new(0, 300, 300), new(1, 300, 300) { Kind = NoteKind.Lift },
            new(2, 400, 600), new(2, 400, 650), new(3, 750, 1100) { Kind = NoteKind.Roll }], allowStacks: true);
        var judge = new Judgement(special, profile: profile) { Timings = new(), Analysis = new(0, 1100) };
        judge.Apply(new(145, 0, true));
        judge.Apply(new(240, 1, true));
        judge.Apply(new(310, 1, false));
        judge.Apply(new(400, 2, true));
        judge.Apply(new(637, 2, false));
        judge.Apply(new(750, 3, true));
        judge.Apply(new(790, 3, false));
        judge.Apply(new(850, 3, true));
        judge.Advance(1200);
        var samples = new HitTiming[judge.Timings.Total];
        judge.Timings.CopyRecent(samples);
        Check(samples is [{ Grade: Grade.Miss, ErrorMs: -155 }, { Edge: TimingEdge.Lift, ErrorMs: 10 },
            { TimeMs: 400 }, { Edge: TimingEdge.Tail, ErrorMs: -13 }, { TimeMs: 750 }] && judge.Analysis.Hits == 3,
            "early miss, lift, one sample per stack edge, no extra roll pulses");

        int total = HitTimings.Capacity + 9;
        var taps = Enumerable.Range(1, total).Select(i => new Note(0, i * 100, i * 100)).ToArray();
        var longChart = new PlayChart(7, taps);
        var dense = new Judgement(longChart) { Timings = new(longChart) };
        foreach (var note in taps)
        {
            dense.Apply(new(note.StartMs, 0, true));
            dense.Apply(new(note.StartMs + 1, 0, false));
        }
        var recent = new HitTiming[HitTimings.Capacity];
        dense.Timings.CopyRecent(recent);
        Check(dense.Timings.Offsets?.Count == total, "plot keeps the entire take beyond HUD capacity");
        Check(recent.Select(h => h.TimeMs).SequenceEqual(taps.TakeLast(recent.Length).Select(n => (double)n.StartMs)),
            "bounded history stays chronological after wraparound");
    }

    private static async Task CheckRate(AudioSession audio, AudioEngineStartRequest track)
    {
        var chart = new PlayChart(4, [new(0, 1000, 1000), new(1, 1000, 1000)]);
        var play = new PlaySession(chart, audio, track, new([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5),
            JudgementProfile.Preset(JudgeStyle.OsuLazer), plan: new(SongMs: 21, VisualMs: -220));
        await play.StartAsync(false, default);
        using (var driver = new RoundDriver(play, null, []))
        {
            var rules = driver.Frame.Rules;
            double boundary = rules.Windows.Perfect.Late;
            double start = play.PositionMs;
            long Stamp(double error) => (long)Math.Round((1000 + error - start) * Stopwatch.Frequency / 1500);
            driver.Input(new(Stamp(boundary - .025), 0, true));
            driver.Input(new(Stamp(boundary + .025), 1, true));
            driver.Update(Stamp(boundary + 30));
            var axis = new HitErrorScale(rules);
            var hits = driver.Frame.RecentTimings.ToArray();
            Check(hits is [{ Grade: Grade.Perfect }, { Grade: Grade.Great }] &&
                Math.Round(hits[0].ErrorMs, 1) == Math.Round(hits[1].ErrorMs, 1) &&
                axis.Position(hits[0]) < axis.Boundary(0, false) && axis.Position(hits[1]) > axis.Boundary(0, false),
                "1.5x inputs with identical rounded readings stay on opposite sides of the actual boundary");
        }
        await play.StopAsync();
    }

    private static void CheckScale()
    {
        ManiaModSet[] rates = [ManiaModSet.Empty, new([ManiaModId.HalfTime], fixedRateSpeedChange: .75),
            new([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.5)];
        foreach (var style in Enum.GetValues<JudgeStyle>())
        foreach (var rate in rates)
        {
            var profile = JudgementProfile.Preset(style);
            var adjusted = profile with { ReleasePercent = 137 };
            if (adjusted.IsValid()) profile = adjusted;
            var rules = new JudgementRules(profile, chartOd: 8.3, mods: rate, chargeNotes: true);
            var axis = new HitErrorScale(rules);
            double limit = Math.Max(rules.EarlyMiss, rules.LateTimeout);
            Check(axis.Bands == profile.GradeCount, "all active bands");
            Verify(rules.Windows, TimingEdge.Press, false);
            if (rules.TimedRelease) Verify(rules.Release, TimingEdge.Tail, false);
            if (rules.Family == JudgeFamily.Bms)
            {
                Verify(rules.ScratchWindows, TimingEdge.Press, true);
                Verify(rules.ScratchRelease, TimingEdge.Tail, true);
            }
            if (rules.Family == JudgeFamily.O2Jam) CheckTempoChange(profile, rate);

            void Verify(HitWindows windows, TimingEdge edge, bool scratch)
            {
                double Position(double ms) => axis.Position(new(0, ms, Grade.Miss, edge, scratch));
                Check(Position(0) == 0, "zero stays centered regardless of score");
                foreach (int sign in new[] { -1, 1 })
                {
                    double previous = 0, previousX = 0;
                    for (int i = 0; i < windows.Count; i++)
                    {
                        double ms = sign * windows[i].Side(sign);
                        if (ms == 0) continue; // stable's 50 is early only.
                        double x = sign * rules.Windows[i].Side(sign) / limit;
                        if (style == JudgeStyle.Bms5 && scratch && edge == TimingEdge.Tail && i == (int)Grade.Good)
                        {
                            Check(ms == previous && windows.Rate(ms) == Grade.Great && Position(ms) == previousX &&
                                windows.Rate(ms + sign * .001) == Grade.Ok &&
                                Math.Abs(Position(ms + sign * .001)) > Math.Abs(x),
                                "5KEY long scratch jumps directly from GREAT to BAD on the rail");
                            previousX = x;
                            continue;
                        }
                        Check(windows.Rate(ms) == (Grade)i && axis.Boundary(i, sign < 0) == x &&
                            Position(ms) == x, $"{style} {edge} band {i} boundary at {ms}");
                        Check(Math.Abs(Position((previous + ms) / 2) - (previousX + x) / 2) < 1e-12,
                            $"{style} {edge} band {i} preserves fractional offsets");
                        (previous, previousX) = (ms, x);
                    }
                }
            }
        }
    }

    private static void CheckTempoChange(JudgementProfile profile, ManiaModSet rate)
    {
        var chart = new PlayChart(4, [new(0, 1000, 2000), new(1, 2000, 2000)],
            new ChartTiming([new(0, 400), new(1500, 200)]));
        var judge = new Judgement(chart, rate, profile) { Timings = new() };
        double before = judge.Rules.WindowsAtBpm(150).Perfect.Early;
        double after = judge.Rules.WindowsAtBpm(300).Perfect.Early;
        judge.Apply(new(1000 - before, 0, true));
        judge.Apply(new(2000 - before, 0, false));
        judge.Apply(new(2000 - after, 1, true));
        Span<HitTiming> hits = stackalloc HitTiming[3];
        judge.Timings.CopyRecent(hits);
        var axis = new HitErrorScale(judge.Rules);
        Check(judge.Timings.Total == 3 && hits[1].Edge == TimingEdge.Tail &&
            hits[1].ErrorMs == -before && hits[2].ErrorMs == -after && before != after,
            "hold retains press tempo while the next head uses the new tempo");
        foreach (var hit in hits)
            Check(Math.Abs(axis.Position(hit) - axis.Boundary(0, true)) < 1e-12,
                "the same early boundary stays aligned through tempo changes");
    }
}
