using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class IntroChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Intro: " + label);
    }

    private static double Remaining(PlaySession play)
    {
        using var driver = new RoundDriver(play, null, []);
        return driver.Frame.IntroSkipMs;
    }

    public static async Task Run()
    {
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var track = new AudioEngineStartRequest("intro", 0, "", 48000, 0);
        var chart = new PlayChart(7, [new(3, 9000, 9000)]);
        var mods = new ManiaModSet([ManiaModId.DoubleTime, ManiaModId.NoPause],
            fixedRateSpeedChange: 1.5, noPauseAllowedPauses: 1);
        var round = new PlaySession(chart, audio, track, mods, plan: new(VisualMs: 450));
        await round.StartAsync(false, default);
        Check(Remaining(round) == 3000, "window follows playback rate, independent of visual delay");
        round.Tick(2999, 1000);
        Check(Remaining(round) == 1, "last available millisecond");
        round.Tick(3000, 1000);
        Check(Remaining(round) == 0, "close three seconds before first note");
        await round.StopAsync();
        await round.StartAsync(false, default);
        round.Tick(500, 1000);
        Check(round.TryPause(false), "consume one pause");
        await round.StopAsync();
        await round.StartAsync(false, default, skipIntro: true);
        Check(round.PositionMs == 6000 && Remaining(round) == 0 && round.CountdownMs == 0 &&
            round.PausesLeft == 0 && round.PlayedMs == 500, "seek keeps play time and pause budget");
        round.Tick(2000, 1000, 3, true);
        Check(round.Judge.Result.Perfect == 1, "first hit at 1.5x");
        await round.StopAsync();
        await round.StartAsync(false, default, countInMs: 5000);
        Check(Remaining(round) == 0, "scheduled round cannot skip");
        await round.StopAsync();
        round.SetPractice(new(0, 9100, true));
        await round.StartAsync(false, default);
        Check(Remaining(round) == 0, "practice range cannot skip");
        await round.StopAsync();

        var early = new PlaySession(new PlayChart(4, [new(0, 500, 500)]) { AudioLeadInMs = 8000 }, audio, track);
        await early.StartAsync(false, default);
        Check(Remaining(early) == 5000, "authored intro before audio zero is skippable");
        await early.StopAsync();
        await early.StartAsync(false, default, skipIntro: true);
        Check(clock.Request is { StartMilliseconds: 0, LeadInMilliseconds: 1500 } &&
            early.PositionMs == -1500 && early.CountdownMs == 0, "skip retains a negative-time approach");
        await early.StopAsync();

        early.SetPractice(PracticeRange.SingleSong(0, 1350, 500, 1));
        await early.StartAsync(false, default);
        Check(Remaining(early) == 5000 && early.CountdownMs == 0, "single song keeps a skippable authored intro");
        await early.StopAsync();

        var second = PracticeRange.SingleSong(7001, 9850, 9000, mods.PlaybackRate);
        var practice = new PlaySession(new PlayChart(7, [new(0, 7000, 7000), new(3, 9000, 9000)]),
            audio, track, mods, plan: new(SongMs: -19, Practice: second));
        await practice.StartAsync(false, default);
        Check(clock.Request is { StartMilliseconds: 7001, LeadInMilliseconds: 680 } &&
            practice.PositionMs == 6000 && practice.CountdownMs == 0 && practice.Chart.Count == 1 &&
            !practice.CanRecord, "short gap pads the approach at 1.5x without playing the preceding song");
        practice.Tick(2000, 1000, 3, true);
        Check(practice.Judge.Result.Perfect == 1, "first practice note follows the same offset and rate");
        await practice.StopAsync();
        await practice.StartAsync(true, default, resumeLeadMs: 500);
        Check(practice.CountdownMs == 500, "resuming a single song keeps the chosen countdown");
        await practice.StopAsync();
        await practice.RetryAsync(default);
        Check(practice.PositionMs == 6000 && practice.CountdownMs == 0, "single-song retry skips countdown");
        await practice.StopAsync();
    }
}
