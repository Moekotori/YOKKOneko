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

    // Replay the selected chart through the same transport and input path as a real round.
    // Clock uses the start snapshot plus an elapsed timestamp, with no device or real-time waits.
    public static async Task PlayAll(PlayChart chart)
    {
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        foreach (var item in OsuManiaModParityCatalog.NativeMania)
        {
            var selection = new ModSelection();
            selection.Toggle(item.Key);
            if (item.Id == ManiaModId.Random) selection.Change(item.Key, "seed", -34);
            var mods = selection.Active;
            var play = new PlaySession(chart, audio, new("test", 0, "", 48000, 0), mods);
            await play.StartAsync(false, default);
            string label = $"{chart.Keys}K {item.Acronym}";
            Check(play.Chart.Keys == chart.Keys && play.Mods.Contains(item.Id) &&
                clock.Request!.PlaybackRate == mods.PlaybackRate && clock.Request.DynamicPlaybackRate == (mods.HasDynamicRate || mods.IsAutomation) &&
                clock.Request.PitchMode == (mods.ChangesAudioPitch ? AudioPitchMode.ScaleWithRate : AudioPitchMode.Preserve) &&
                clock.Request.FixedFrequencyScale == mods.FixedAudioFrequencyScale, label + " start");
            long Stamp(double ms) => (long)Math.Round((ms - clock.PlaybackTimeMilliseconds) * 1000 / clock.PlaybackRate);
            if (!mods.IsAutomation)
                foreach (var input in ManiaBeatmapModTransformer.AutoInputs(play.Chart, mods))
                    play.Tick(Stamp(input.TimeMs), 1_000_000, input.Lane, input.Down);
            play.Tick(Stamp(play.Chart.EndMs + 3100), 1_000_000);
            Check(play.Finished && !play.Judge.Failed && play.Judge.Result.Perfect == play.Judge.Total &&
                play.Judge.Score == Math.Round(1_000_000 * mods.ScoreMultiplier), label + " finish " + play.Judge.Result);
            if (mods.HasTimeRamp) Check(play.Rate == mods.TimeRampFinalRate, label + " final rate");
            await play.StopAsync();
            Check(clock.MusicVolume == .6 && clock.HitSoundVolume == 1 && clock.MetronomeVolume == 0, label + " reset");
            await play.StartAsync(false, default);
            Check(!play.Finished && play.Judge.Result.Count == 0 && play.Rate == mods.PlaybackRate &&
                play.PausesLeft == (item.Id == NoPause ? mods.NoPauseAllowedPauses : int.MaxValue) &&
                play.Mods.Fingerprint == mods.Fingerprint, label + " retry");
            await play.StopAsync();
        }
    }

    public static async Task Run()
    {
        CheckVisibility();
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
        Check(selection.Active.PlaybackRateMod == HalfTime && selection.PlaybackRate.Value == .1 &&
            selection.Active.ScoreMultiplier > 0, "slow slider");
        selection.SetPlaybackRate(1);
        Check(selection.Active.PlaybackRateMod == null && selection.PlaybackRate.Value == 1, "neutral slider");
        selection.SetPlaybackRate(selection.PlaybackRate.Max);
        Check(selection.Active.PlaybackRateMod == DoubleTime && selection.PlaybackRate.Value == 3, "fast slider");
        selection.SetPlaybackRate(1.05);
        Check(selection.PlaybackRate.Value == 1.05, "keep 0.05 rate steps");
        for (int i = 1; i <= 30; i++)
        {
            selection.SetPlaybackRate(i / 10d);
            var saved = new ModSelection();
            Check(selection.PlaybackRate.Step == .05 && selection.PlaybackRate.Value == i / 10d &&
                saved.Load(selection.Save()) && saved.Active.Equals(selection.Active), $"rate tick {i}");
        }
        selection.Toggle("flashlight");
        selection.Change("flashlight", "size", 1.025);
        Check(selection.Active.FlashlightSizeMultiplier == 1.05, "typed FL size at half step");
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
        foreach (int keys in new[] { 4, 7 })
        {
            var sparse = new PlayChart(keys, [new(0, 0, 300), new(1, 200, 200)]);
            var kept = ManiaBeatmapModTransformer.Apply(sparse, new([Invert, Mirror]));
            Check(kept.Count == 2 && kept.Lane(keys - 1)[0].EndMs == 300 &&
                kept.Lane(keys - 2)[0].StartMs == 200, "sparse invert preserves notes and mirror");
        }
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
        var custom = new ModSelection();
        custom.Toggle("difficulty-adjust");
        custom.Change("difficulty-adjust", "od", 8.77);
        custom.Change("difficulty-adjust", "hp", 6.43);
        var adjusted = new Judgement(tap, custom.Active);
        adjusted.Apply(new(30, 0, true));
        Check(adjusted.Result.Great == 1 && custom.Active.DifficultyAdjustOverallDifficulty == 8.8 &&
            custom.Active.DifficultyAdjustDrainRate == 6.4, "DA uses the displayed OD and HP steps");
        var sudden = new Judgement(chart, new([SuddenDeath]));
        sudden.Advance(2000);
        Check(sudden.Failed && sudden.Result.Count == 1, "stop at first failing deadline");
        var ac = new Judgement(chart, new([AccuracyChallenge]));
        ac.Advance(200);
        Check(ac.Health.Failed == Failure.Accuracy, "unreachable target");
        var mines = new PlayChart(4, [new(0, 0, 0), new(1, 100, 100) { Kind = NoteKind.Mine },
            new(2, 200, 200) { Kind = NoteKind.Mine }]);
        ac = new(mines, new([AccuracyChallenge]));
        ac.Apply(new(45, 0, true));
        Check(ac.Health.Failed == Failure.Accuracy, "avoiding mines cannot raise a Great to 90%");
        ac = new(mines, new([AccuracyChallenge]));
        ac.Apply(new(0, 0, true));
        ac.Apply(new(100, 1, true));
        Check(ac.Health.Failed == Failure.Accuracy && ac.Result.Accuracy == .5, "hit mines lower AC");
        var boundary = new PlayChart(4, Enumerable.Range(0, 10).Select(i => new Note(0, i * 250, i * 250)));
        foreach (var mode in Enum.GetValues<ManiaAccuracyMode>())
        {
            ac = new(boundary, new([AccuracyChallenge], accuracyChallengeMinimum: .97, accuracyChallengeMode: mode));
            for (int i = 0; i < 10; i++)
            {
                ac.Apply(new(i * 250 + (i == 9 ? 45 : 0), 0, true));
                ac.Apply(new(i * 250 + 60, 0, false));
            }
            Check(!ac.Failed && ac.Result.Accuracy == .97, "exactly meeting AC " + mode);
        }
        var nr = new Judgement(chart, new([NoRelease]));
        nr.Apply(new(0, 1, true));
        nr.Apply(new(400, 1, false));
        Check(nr.Result.Perfect == 1 && nr.Score == 225000, "no release and score");
        var many = new PlayChart(4, Enumerable.Range(0, 80).Select(i => new Note(0, i * 250, i * 250)));
        foreach (var gauge in new[] { IidxHardGauge, Lr2HardGauge, BeatorajaHardGauge })
        {
            var hard = new Judgement(many, new([gauge]));
            hard.Advance(30000);
            Check(hard.Health.Failed == Failure.Health && hard.Result.Count < 20, "hard gauge " + gauge);
        }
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
        foreach (double speed in new[] { .1, .2, 3 })
        {
            selection.Clear();
            selection.SetPlaybackRate(speed);
            var atSpeed = new PlaySession(chart, audio, track, selection.Active.With(Autoplay, true));
            await atSpeed.StartAsync(false, default);
            Check(clock.Request?.PlaybackRate == speed && atSpeed.Rate == speed &&
                clock.Request.LeadInMilliseconds == 2000 && atSpeed.CountdownMs == 0, $"transport at {speed}x");
            atSpeed.Tick(2000 + (long)Math.Ceiling(2000 / speed), 1000);
            Check(atSpeed.Finished && atSpeed.Judge.Result.Perfect == chart.Count, $"autoplay at {speed}x");
            await atSpeed.StopAsync();
        }
        var session = new PlaySession(chart, audio, track, new([Autoplay, Nightcore, NoPause, ConstantSpeed],
            fixedRateSpeedChange: 1.25, noPauseAllowedPauses: 1));
        await session.StartAsync(false, default);
        Check(clock.Request is { PlaybackRate: 1.25, FixedFrequencyScale: 1.5 } && session.CountdownMs == 0 &&
            session.ScrollPosition(900) == 900, "NC and CS");
        session.Tick(2100, 1000);
        Check(session.Judge.Holding(1) && session.TryPause(false) && session.TryPause(false), "unlimited autoplay pause");
        await session.StopAsync();
        await session.StartAsync(true, default);
        session.Tick(2500, 1000);
        Check(session.Judge.Result.Perfect == chart.Count, "auto hold resume and adjacent press");
        await session.StartAsync(false, default);
        Check(session.PausesLeft == int.MaxValue && session.Judge.Result.Count == 0, "autoplay retry reset");
        session.Tick(4000, 1000);
        Check(session.Finished && session.Judge.Result.Perfect == chart.Count, "auto large frame");
        await session.StopAsync();
        var manual = new PlaySession(chart, audio, track, new([NoPause], noPauseAllowedPauses: 1));
        await manual.StartAsync(false, default);
        Check(manual.TryPause(true) && manual.Pauses == 0 && manual.PausesLeft == 1, "focus loss is not a manual pause");
        Check(manual.TryPause(false) && !manual.TryPause(false) && manual.Pauses == 1 && manual.PausesLeft == 0,
            "only accepted pauses count against the allowance");
        await manual.StopAsync(paused: true);
        await manual.StartAsync(true, default);
        Check(manual.Pauses == 1 && manual.PausesLeft == 0, "resume retains pauses");
        await manual.RetryAsync(default);
        Check(manual.Pauses == 0 && manual.PausesLeft == 1 && manual.Retries == 1, "retry resets pauses");
        await manual.StopAsync();
        var unlimited = new PlaySession(chart, audio, track);
        await unlimited.StartAsync(false, default);
        Check(unlimited.TryPause(false) && unlimited.TryPause(false) && unlimited.Pauses == 2 &&
            unlimited.PausesLeft == int.MaxValue, "unlimited pauses still count");
        await unlimited.StopAsync();
        var ramp = new PlaySession(chart, audio, track, new([WindUp, Muted], mutedComboCount: 0));
        await ramp.StartAsync(false, default);
        Check(clock.MusicVolume == 0 && clock.MetronomeVolume == .6, "relative mute");
        ramp.Tick(2500, 1000);
        Check(clock.PlaybackRate == 1.33 && clock.Clicks == 1, "ramp and click");
        await ramp.StopAsync();
        Check(clock.MusicVolume == .6 && clock.MetronomeVolume == 0, "restore menu gain");
        foreach (int keys in new[] { 4, 7 })
            CheckCombinations(SpecialNotes(keys));
        var special = SpecialNotes(7);
        foreach (var style in Enum.GetValues<JudgeStyle>())
        foreach (var mod in new[] { Autoplay, Cinema })
        {
            var demo = new PlaySession(special, audio, track, new([mod, DoubleTime]), JudgementProfile.Preset(style));
            await demo.StartAsync(false, default);
            demo.Tick(4000, 1000);
            Check(demo.Finished && demo.Judge.Result is { AvoidedMines: 3, HoldDrops: 0 } &&
                demo.Judge.Result.Perfect == demo.Judge.Total - 3 && Enumerable.Range(0, 7).All(i => !demo.IsDown(i)),
                $"{mod} {style} special notes {demo.Judge.Result}");
            await demo.StopAsync();
        }
        Console.WriteLine("Mod checks passed");
    }

    private static PlayChart SpecialNotes(int keys) => new(keys, [
        new(0, 0, 0), new(0, 150, 150) { Kind = NoteKind.Lift },
        new(1, 0, 300), new(1, 390, 390) { Kind = NoteKind.Lift },
        new(2, 0, 600) { Kind = NoteKind.Roll }, new(2, 600, 600) { Kind = NoteKind.Lift },
        new(3, 500, 500) { Kind = NoteKind.Mine }, new(3, 510, 510) { Kind = NoteKind.Mine }, new(3, 525, 525),
        new(keys - 1, 0, 400), new(keys - 1, 400, 400) { Kind = NoteKind.Mine }
    ]);

    private static void CheckCombinations(PlayChart chart)
    {
        void Replay(ManiaModSet mods, JudgementProfile profile)
        {
            var converted = ManiaBeatmapModTransformer.Apply(chart, mods);
            var judge = new Judgement(converted, mods, profile);
            foreach (var input in ManiaBeatmapModTransformer.AutoInputs(converted, mods, profile))
                judge.Apply(input);
            judge.Advance(converted.EndMs + 1000);
            Check(!judge.Failed && judge.Result is { AvoidedMines: 3, HoldDrops: 0, Accuracy: 1 } &&
                judge.Result.Perfect == judge.Total - 3 && !Enumerable.Range(0, chart.Keys).Any(judge.IsDown),
                $"{chart.Keys}K {profile.Style} {mods.Fingerprint} special notes {judge.Result}");
        }

        var available = OsuManiaModParityCatalog.NativeMania;
        int pairs = 0;
        for (int i = 0; i < available.Count; i++)
        {
            var single = new ManiaModSet([available[i].Id]);
            foreach (var style in Enum.GetValues<JudgeStyle>()) Replay(single, JudgementProfile.Preset(style));
            for (int j = i + 1; j < available.Count; j++)
            {
                var pair = single.With(available[j].Id, true);
                if (!pair.Contains(available[i].Id)) continue;
                Replay(pair, JudgementProfile.Default);
                pairs++;
            }
        }
        Check(pairs == 443, "compatible native Mod pair count");
        Console.WriteLine($"{chart.Keys}K: all Mods across {Enum.GetValues<JudgeStyle>().Length} presets and {pairs} compatible pairs passed");
    }

    private static void CheckVisibility()
    {
        var fade = ManiaVisibilityPolicyResolver.Resolve(new([FadeIn]), 0);
        var hidden = ManiaVisibilityPolicyResolver.Resolve(new([Hidden]), 200);
        Check(fade.Mode == ManiaVisibilityMode.FadeIn && hidden.Mode == ManiaVisibilityMode.Hidden &&
            fade.CoverDirection != hidden.CoverDirection && hidden.Coverage > fade.Coverage, "FI and HD");
        var cover = ManiaVisibilityPolicyResolver.Resolve(new([Cover], coverCoverage: .7,
            coverDirection: ManiaCoverDirection.AgainstScroll), 0);
        Check(cover is { Mode: ManiaVisibilityMode.Cover, Coverage: .7, CoverDirection: ManiaCoverDirection.AgainstScroll },
            "CO direction and coverage");
        var light = new ManiaModSet([Flashlight], flashlightSizeMultiplier: 2, flashlightComboBasedSize: true);
        Check(ManiaVisibilityPolicyResolver.Resolve(light, 0).FlashlightSize == 100 &&
            ManiaVisibilityPolicyResolver.Resolve(light, 200).FlashlightSize == 62.5, "FL size and shrink");
    }
}
