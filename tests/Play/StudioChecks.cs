using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Runtime.Audio;

internal static class StudioChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("studio: " + message);
    }

    private static async Task HoldAfterAudio()
    {
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var chart = new PlayChart(4, [new(0, 500, 2500)]);
        var play = new PlaySession(chart, audio, new("demo", 0, "", 48000, 0),
            new ManiaModSet([ManiaModId.Autoplay]));
        await play.StartAsync(false, default);
        play.SetReplaySpeed(.5);
        play.Tick(clock.At(2000), 1000);
        Check(!play.Finished && play.Judge.Holding(0), "a hold can outlast the music");
        play.Tick(clock.At(2500) + 449, 1000);
        Check(!play.Finished && play.Judge.Result.Perfect == play.Judge.Total, "allow final release feedback");
        play.Tick(clock.At(2500) + 450, 1000);
        Check(play.Finished, "slow playback still leaves 450 real ms after the tail");
        await play.StopAsync();
    }

    public static async Task Run()
    {
        await ReplayTransportChecks.Run();
        await OffsetChecks.Run();
        await IntroChecks.Run();
        await CalibrationChecks.Run();
        await HoldAfterAudio();
        var queue = new LaneInputQueue();
        queue.Capture(10, 3, true);
        queue.Capture(11, 3, true);
        queue.Capture(17, 3, false);
        Check(!queue.TryRead(9, out _) && queue.TryRead(10, out var first) && first == new LaneInput(10,3,true) &&
            !queue.TryRead(16, out _) && queue.TryRead(17, out var up) && !up.Down, "edge order and autorepeat");
        for (int i = 0; i < 512; i++) queue.Capture(100 + i, 0, i % 2 == 0);
        Check(queue.Overflowed, "visible input loss");
        var chart = new PlayChart(4, [new(0, 100, 800), new(2, 1000, 1000), new(3, 1200, 1200)])
            { ReplayOffsetMs = 145 };
        var driver = new Clock();
        await using var audio = new AudioSession(driver);
        var track = new AudioEngineStartRequest("demo", 0, "", 48000, 0);
        var scheduled = new PlaySession(chart, audio, track);
        await scheduled.StartAsync(false, default, countInMs: 4500);
        Check(scheduled.CountdownMs == 4500, "scheduled room start keeps its countdown");
        await scheduled.StopAsync();
        await scheduled.RetryAsync(default);
        Check(scheduled.CountdownMs == 0 && scheduled.Retries == 1, "only a manual retry counts and clears the scheduled countdown");
        await scheduled.StopAsync();
        var roll = new Judgement(new PlayChart(4, [new(0, 100, 800) { Kind = NoteKind.Roll }]));
        roll.Apply(new(100, 0, true));
        Check(roll.Holding(0) && !roll.NeedsRegrip(0), "rolls need repeated taps, not a held key");
        var plan = new RoundPlan(24, -7, 3, 45, 50, 30);
        var profile = new JudgementProfile(Custom: new HitWindows(new(21, 20), new(55, 50), new(139, 128)));
        var live = new PlaySession(chart, audio, track, profile: profile, plan: plan);
        await live.StartAsync(false, default);
        live.Tick(2000, 1000, 0, true);
        Check(live.Judge.Holding(0) && live.Judge.TimeMs == 100 && live.DisplayTimeMs == 55, "offsets once");
        Check(driver.MusicVolume == .3 && driver.HitSoundVolume == .3, "independent volume");
        live.Tick(2200, 1000);
        await live.StopAsync();
        Check(live.RegripMask == 1 && live.NoteDensity.Span[^1] > 0, "show held lane and last tap at the chart boundary");
        Check(driver.MusicVolume == .6 && driver.HitSoundVolume == 1, "menu mix restored");
        driver.SetMixVolumes(.5, .5, 0);
        live.SetPausedMix(80, 0);
        await live.StartAsync(true, default);
        Check(driver.MusicVolume == .4 && driver.HitSoundVolume == 0, "resume uses edited master, music and hits");
        Check(live.Retries == 0 && live.RegripMask == 1, "resume retains the hold without counting as a retry");
        Check(driver.Request!.StartMilliseconds == 320 && live.CountdownMs == 1500, "resume inverse mapping");
        live.Tick(1000, 1000, 0, true);
        live.Tick(2010, 1000, 0, false);
        live.Tick(2190, 1000, 2, true);
        live.Tick(2199, 1000, 2, false);
        live.Tick(2410, 1000, 3, true);
        live.Tick(3500, 1000);
        Check(live.Finished && live.Judge.Result.Perfect == 3 && live.PlayedMs == 2300, "resume deterministic");
        var analysis = live.Judge.Analysis!;
        Check(analysis.Hits == 3 && analysis.Early == 1 && analysis.Late == 1 && analysis.MedianMs == 0 &&
            analysis.Histogram().Sum() == 3 && analysis.Curve()[^1] == 1 && analysis.SpreadMs > 8, "timing");
        await live.StopAsync();
        Check(driver.MusicVolume == .5 && driver.HitSoundVolume == .5, "keep the new master on exit");
        scheduled.SetPausedMix(0, 50);
        await scheduled.RetryAsync(default);
        await scheduled.RetryAsync(default);
        Check(driver.MusicVolume == 0 && driver.HitSoundVolume == .25, "live retry does not compound a new mix");
        await scheduled.StopAsync();
        scheduled.SetPausedMix(100, 100);
        await scheduled.RetryAsync(default);
        Check(driver.MusicVolume == .5 && driver.HitSoundVolume == .5, "reset mix on retry");
        await scheduled.StopAsync();
        driver.SetMixVolumes(.6, 1, 0);
        foreach (int delay in new[] { 500, 2500, 5000 })
        {
            var test = new PlaySession(chart, audio, track, plan: plan);
            await test.StartAsync(false, default, resumeLeadMs: delay);
            Check(driver.Request!.LeadInMilliseconds == 1880 && test.CountdownMs == 0, "resume setting must not affect retry");
            test.Tick(2000, 1000, 0, true);
            test.Tick(2200, 1000);
            await test.StopAsync();
            await test.StartAsync(true, default, resumeLeadMs: delay);
            Check(test.CountdownMs == delay && driver.Request.StartMilliseconds == 320, "selected resume delay");
            test.Tick(delay - 10, 1000, 0, true);
            Check(test.DisplayTimeMs == 255 && test.IsDown(0), "frozen during preparation");
            test.Tick(delay + 500, 1000, 0, false);
            Check(test.Judge.Result.Perfect == 1, "hold across adjusted resume");
            await test.StopAsync();
        }
        var pair = new Judgement(new PlayChart(4, [new(0, 100, 100), new(1, 300, 300)]))
            { Analysis = new(100, 300) };
        pair.Apply(new(80, 0, true));
        pair.Apply(new(320, 1, true));
        Check(pair.Analysis.MedianMs == 0, "symmetric pairs do not suggest a biased offset");
        var root = Directory.CreateTempSubdirectory("neko-studio");
        try
        {
            var store = new ReplayStore(root.FullName);
            string id = store.Save("key", ChartFormat.OsuMania, 4, 20, profile, live.Mods, live.Recording!.Inputs);
            var saved = new ReplayStore(root.FullName).Open(id, "key", ChartFormat.OsuMania, 4);
            Check(saved.Offset == 20 && saved.Replay.Profile == profile &&
                saved.Replay.Inputs.SequenceEqual(live.Recording.Inputs), "file roundtrip");
            foreach (double speed in new[] { .5, 1d, 2d })
            {
                var watch = new PlaySession(chart, audio, track, replay: saved.Replay,
                    plan: new RoundPlan { RecordedOffset = saved.Offset });
                watch.SetReplaySpeed(speed);
                await watch.StartAsync(false, default);
                Check(watch.CountdownMs == 0, "replay starts without a countdown");
                watch.Tick(2100, 1000);
                await watch.StopAsync();
                await watch.StartAsync(true, default, resumeLeadMs: 2500);
                Check(watch.CountdownMs == 2500, "replay preparation follows real time");
                watch.Tick(12000, 1000);
                Check(watch.Judge.Result == live.Judge.Result && watch.Finished && !watch.CanRecord &&
                    driver.PlaybackRate == speed, "exact watch at " + speed);
                await watch.StopAsync();
                await watch.SeekReplayAsync(550, default);
                Check(watch.RegripMask == 0, "recorded holds never request live input");
                Check(driver.Request.StartMilliseconds == 570 && watch.Judge.Holding(0) && watch.IsDown(0) &&
                    watch.Judge.TimeMs == 550 && driver.PlaybackRate == speed, "seek through a recorded re-grip");
                await watch.StopAsync();
                await watch.SeekReplayAsync(1090, default);
                Check(!watch.IsDown(0) && watch.Judge.Result.Perfect == 2, "forward seek");
                await watch.StopAsync();
                await watch.SeekReplayAsync(50, default);
                Check(watch.Judge.Result.Count == 0 && !watch.IsDown(0), "backward seek clears old history");
                watch.Tick(12000, 1000);
                Check(watch.Judge.Result == live.Judge.Result && watch.Judge.Analysis!.Hits == analysis.Hits,
                    "seek and straight playback must agree");
                await watch.StopAsync();
            }
            var foreign = new PlayReplay(ChartFormat.OsuMania, "key", "other", 4, profile,
                ManiaModSet.Empty, [new(-45, 0, true), new(655, 0, false), new(855, 2, true), new(1055, 3, true)]);
            var imported = new PlaySession(chart, audio, track, replay: foreign);
            Check(imported.ReplayDensity.Length == 120 && imported.ReplayDensity.Span[10] == 255 &&
                imported.ReplayDensity.Span[80] == 0, "input density includes origin and excludes releases");
            await imported.StartAsync(false, default);
            imported.Tick(12000, 1000);
            Check(imported.Judge.Result.Perfect == 3, "only external inputs are translated from source time");
            await imported.StopAsync();
            await imported.SeekReplayAsync(100, default);
            Check(imported.IsDown(0) && imported.Judge.Holding(0), "source origin at seek boundary");
            imported.Tick(12000, 1000);
            Check(imported.Judge.Result.Perfect == 3, "no duplicate event on seek");
            await imported.StopAsync();
            var mods = new ManiaModSet([ManiaModId.DoubleTime, ManiaModId.Random],
                randomSeed: 143, fixedRateSpeedChange: 1.25);
            string empty = store.Save("key", ChartFormat.Malody, 4, 0, profile, mods, []);
            Check(store.Open(empty, "key", ChartFormat.Malody, 4).Replay.Mods.Fingerprint == mods.Fingerprint, "empty round");
            void Reject(string file, string identity)
            {
                try { store.Open(file, identity, ChartFormat.OsuMania, 4); throw new Exception("invalid replay opened"); }
                catch (InvalidDataException) { }
            }
            Reject(id, "wrong");
            Reject("../" + id, "key");
            File.AppendAllText(Path.Combine(root.FullName, "replays", id + ".ynr"), "!");
            Reject(id, "key");
        }
        finally { root.Delete(true); }
        live.SetPractice(new(300, 1100, true));
        await live.StartAsync(false, default);
        Check(!live.CanRecord && live.Chart.Lane(0)[0].StartMs == 300 && live.Chart.Count == 2 &&
            driver.Request.StartMilliseconds == 320 && live.CountdownMs == 1500, "practice slice");
        await live.StopAsync();
        await live.StartAsync(true, default, resumeLeadMs: 500);
        Check(live.CountdownMs == 500, "pause during practice lead-in");
        live.Tick(510, 1000);
        Check(live.CountdownMs == 0 && live.PositionMs < 300, "one countdown per resume");
        await live.StopAsync();
        await live.StartAsync(false, default);
        live.Tick(1500, 1000, 0, true);
        live.Tick(2200, 1000, 2, true);
        live.Tick(2300, 1000);
        Check(live.Finished && live.Judge.Result.Perfect == 2, "practice finish");
        await live.StartAsync(false, default);
        Check(live.Judge.Result.Count == 0 && live.PlayedMs == 0 && live.Retries == 0, "automatic practice loop is not a retry");
        await live.StopAsync();
        var dense = new PlayChart(7, Enumerable.Range(0, 80).Select(i => new Note(i % 3, i * 135, i * 135)));
        var regular = ChartDifficulty.Calculate(dense, ManiaModSet.Empty);
        var fast = ChartDifficulty.Calculate(dense, new ManiaModSet([ManiaModId.DoubleTime]));
        Check(fast.Stars > regular.Stars && fast.PeakNps > regular.PeakNps, "speed strain");
        var records = PlayerStats.Read([new("a", 123, .9, 12, 100, "") { Keys = 4, DurationMs = 1730, Difficulty = 2 },
            new("b", 100, 1, 14, 101, "") { Keys = 7, DurationMs = 1500, Difficulty = 3 }], StarAlgorithm.Neko);
        Check(records is { Points: 223, Combo: 14, TimeMs: 3230, FourKeys: 1, SevenKeys: 1 }
            && records.FourTrend.Length == 1 && records.SevenTrend[0] == 3, "stats");
        Console.WriteLine("Input, practice, calibration, local trace, results and skill checks passed");
    }
}
