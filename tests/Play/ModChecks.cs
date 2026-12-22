using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using static YokkoNeko.Core.Mods.ManiaModId;

static class ModChecks
{
    private static void Check(bool pass, string what)
    {
        if (!pass) throw new Exception("Mods: " + what);
    }

    public static async Task Run()
    {
        var selection = new ModSelection();
        var available = OsuManiaModParityCatalog.NativeMania;
        Check(available.Count == 32, "native Mania only");
        foreach (var item in available)
        {
            selection.Clear();
            selection.Toggle(item.Key);
            foreach (var option in selection.Options(item.Key))
            {
                selection.Change(item.Key, option.Name, option.Max);
                selection.Change(item.Key, option.Name, option.Min);
            }
            var mods = selection.Active;
            var copy = ManiaModConfigurationCodec.Restore(ManiaModConfigurationCodec.Capture(mods));
            Check(copy.Equals(mods) && copy.Fingerprint == mods.Fingerprint, item.Key);
            foreach (var other in available)
                Check(mods.With(other.Id, true).Contains(other.Id), "toggle " + other.Key);
        }
        selection = new ModSelection();
        selection.SetPlaybackRate(selection.PlaybackRate.Min);
        Check(selection.Active.PlaybackRateMod == HalfTime && selection.PlaybackRate.Value == .5, "slow slider");
        selection.SetPlaybackRate(1);
        Check(selection.Active.PlaybackRateMod == null && selection.PlaybackRate.Value == 1, "neutral slider");
        selection.SetPlaybackRate(selection.PlaybackRate.Max);
        Check(selection.Active.PlaybackRateMod == DoubleTime && selection.PlaybackRate.Value == 2, "fast slider");
        selection.Clear();
        selection.Toggle("random");
        selection.Change("random", "seed", -34);
        selection.Toggle("cover");
        selection.Change("cover", "coverage", 69);
        selection.Toggle("hidden");
        selection.Toggle("nightcore");
        selection.Toggle("autoplay");
        var restored = new ModSelection();
        Check(restored.Load(selection.Save()) && !restored.Active.IsAutomation &&
            restored.Active.RandomSeed == -34 && restored.Active.Contains(Hidden), "active persistence");
        restored.Toggle("cover");
        Check(!restored.Active.Contains(Hidden) && restored.Active.CoverCoverage == .69, "remembered settings");
        Check(!restored.Load("{bad") && restored.Active.RandomSeed == -34, "invalid preferences");
        restored.Toggle("wind-down");
        Check(restored.Active.FixedRateMod == null && restored.Active.ChangesAudioPitch, "rate defaults");
        restored.SetPlaybackRate(1.23);
        Check(restored.Active.PlaybackRateMod == WindDown && restored.PlaybackRate.Value == restored.Active.TimeRampInitialRate,
            "slider does not override a ramp");
        restored.Toggle("adaptive-speed");
        restored.Toggle("cinema");
        Check(!restored.Active.HasAdaptiveSpeed && restored.Active.IsCinema, "automation conflicts");
        var timing = new ChartTiming([new(0, 500), new(250, -50), new(500, 400)]);
        Check(timing.ScrollPosition(500) == 750 && timing.ScrollPosition(900) == 1250, "inherited SV");
        var chart = new PlayChart(7, [new(1, 0, 500), new(1, 500, 500), new(4, 500, 500), new(1, 1000, 1000)], timing);
        var mirror = ManiaBeatmapModTransformer.Apply(chart, new([Mirror, HoldOff]));
        Check(!mirror.Lane(5)[0].IsHold && chart.Lane(1)[0].IsHold, "mirror + taps");
        var invert = ManiaBeatmapModTransformer.Apply(chart, new([Invert]));
        Check(invert.Count == 2 && invert.Lane(1)[0].EndMs == 400, "invert gap at BPM change");
        var shuffled = ManiaBeatmapModTransformer.Apply(chart, restored.Active);
        var again = ManiaBeatmapModTransformer.Apply(chart, restored.Active);
        for (int i = 0; i < 7; i++) Check(shuffled.Lane(i).SequenceEqual(again.Lane(i)), "seed");
        var tap = new PlayChart(4, [new(0, 0, 0)]);
        var classic = new Judgement(tap, new([Classic]));
        classic.Apply(new(16.5, 0, true));
        Check(classic.Result.Perfect == 1, "classic boundary");
        var strict = new Judgement(tap, new([Perfect], perfectRequirePerfectHits: true));
        strict.Apply(new(41, 0, true));
        Check(strict.Health.Failed == Failure.Perfect, "strict perfect");
        var sudden = new Judgement(chart, new([SuddenDeath]));
        sudden.Advance(2000);
        Check(sudden.Failed && sudden.Result.Count == 1, "stop at first failing deadline");
        var ac = new Judgement(chart, new([AccuracyChallenge]));
        ac.Advance(200);
        Check(ac.Health.Failed == Failure.Accuracy, "unreachable target");
        var nr = new Judgement(chart, new([NoRelease]));
        nr.Apply(new(0, 1, true));
        nr.Apply(new(400, 1, false));
        Check(nr.Result.Perfect == 1 && nr.Score == 225000, "no release and score");
        var many = new PlayChart(4, Enumerable.Range(0, 80).Select(i => new Note(0, i * 250, i * 250)));
        var hard = new Judgement(many, new([IidxHardGauge]));
        hard.Advance(30000);
        Check(hard.Health.Failed == Failure.Health && hard.Result.Count < 20, "hard gauge");
        var nf = new Judgement(many, new([HardRock, NoFail]));
        nf.Advance(30000);
        Check(!nf.Failed && nf.Health.Value == 0 && nf.Result.Count == many.Count, "no fail");
        var easy = new Judgement(many, new([Easy]));
        easy.Advance(10000);
        Check(!easy.Failed && easy.Health.Lives == 1, "extra lives");
        var adaptive = new Judgement(many, new([AdaptiveSpeed]));
        adaptive.Advance(2500);
        var stepped = new Judgement(many, new([AdaptiveSpeed]));
        for (int ms = 0; ms <= 2500; ms += 10) stepped.Advance(ms);
        Check(adaptive.Adaptive!.CurrentRate < 1 &&
            Math.Abs(adaptive.Adaptive.CurrentRate - stepped.Adaptive!.CurrentRate) < 1e-8, "adaptive frame independence");

        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        AudioEngineStartRequest track = new("test", 0, "", 48000, 0);
        var session = new PlaySession(chart, audio, track, new([Autoplay, Nightcore, NoPause, ConstantSpeed],
            fixedRateSpeedChange: 1.25, noPauseAllowedPauses: 1));
        await session.StartAsync(false, default);
        Check(clock.Request is { PlaybackRate: 1.25, FixedFrequencyScale: 1.5 } && session.CountdownMs == 1500 &&
            session.ScrollPosition(900) == 900, "NC and CS");
        session.Tick(1600, 1000);
        Check(session.Judge.Holding(1) && session.TryPause(false) && !session.TryPause(false), "pause allowance");
        await session.StopAsync();
        await session.StartAsync(true, default);
        session.Tick(2500, 1000);
        Check(session.Judge.Result.Perfect == chart.Count, "auto hold resume and adjacent press");
        await session.StartAsync(false, default);
        Check(session.PausesLeft == 1 && session.Judge.Result.Count == 0, "retry reset");
        session.Tick(4000, 1000);
        Check(session.Finished && session.Judge.Result.Perfect == chart.Count, "auto large frame");
        var ramp = new PlaySession(chart, audio, track, new([WindUp, Muted], mutedComboCount: 0));
        await ramp.StartAsync(false, default);
        Check(clock.MusicVolume == 0 && clock.MetronomeVolume == .6, "relative mute");
        ramp.Tick(2000, 1000);
        Check(clock.PlaybackRate == 1.33 && clock.Clicks == 1, "ramp and click");
        await ramp.StopAsync();
        Check(clock.MusicVolume == .6 && clock.MetronomeVolume == 0, "restore menu gain");
        Console.WriteLine("Mod checks passed");
    }
}
