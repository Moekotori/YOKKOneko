using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class OffsetChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("offset: " + label);
    }

    private static void Reject(PlaySession round)
    {
        try { round.SetOffsets(0, 0, 0, 0); }
        catch (InvalidOperationException) { return; }
        throw new Exception("retimed a running or recorded round");
    }

    public static async Task Run()
    {
        Check(RoundPlan.TotalOffset(700, -1200, 1600) == 1000 &&
            RoundPlan.TotalOffset(-501, 1200, -1600) == -1000, "per-source bounds");
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        var track = new AudioEngineStartRequest("offset", 0, "", 48000, 0);
        var chart = new PlayChart(4, [new(0, 100, 800), new(2, 1000, 1000)]);
        var round = new PlaySession(chart, audio, track, plan: new RoundPlan(SongMs: 20));
        await round.StartAsync(false, default);
        Reject(round);
        round.Tick(1620, 1000, 0, true);
        round.Tick(1820, 1000);
        await round.StopAsync();
        round.SetOffsets(10, -41, 1, -20);
        await round.StartAsync(true, default, resumeLeadMs: 500);
        Check(clock.Request!.StartMilliseconds == 270 && round.CountdownMs == 500 &&
            round.Judge.TimeMs == 300 && round.DisplayTimeMs == 320, "inverse seek with an active hold");
        round.Tick(480, 1000, 0, true);
        round.Tick(1000, 1000, 0, false);
        round.Tick(1200, 1000, 2, true);
        round.Tick(3500, 1000);
        await round.StopAsync();
        Check(round.Judge.Result.Perfect == 2 && round.Recording!.Inputs[0].TimeMs == 100,
            "old hits unchanged, new hits use corrected audio time");
        var trace = new PlayReplay(ChartFormat.OsuMania, "test", "", 4, round.Profile, round.Mods,
            round.Recording!.Inputs, local: true);
        var watch = new PlaySession(chart, audio, track, replay: trace, plan: new() { RecordedOffset = -30 });
        Reject(watch);
        await watch.StartAsync(false, default);
        watch.Tick(5000, 1000);
        Check(watch.Judge.Result == round.Judge.Result, "retimed input trace replays unchanged");
        await watch.StopAsync();

        var taps = new PlayChart(7, Enumerable.Range(0, 13).Select(i => new Note(i % 7, 200 * i, 200 * i)));
        var test = new PlaySession(taps, audio, track, plan: new RoundPlan(SongMs: 5));
        foreach (int error in new[] { 9, -8 })
        {
            await test.StartAsync(false, default);
            int previous = test.Plan.SongMs;
            for (int i = 0; i < 12; i++)
            {
                Check(test.SuggestedSongMs == null, "no recommendation before 12 heads");
                int at = 1500 + 200 * i + test.Plan.OffsetMs + error;
                test.Tick(at, 1000, i % 7, true);
                test.Tick(at + 25, 1000, i % 7, false);
            }
            await test.StopAsync();
            Check(test.SuggestedSongMs == previous + error, "suggestion sign and retry baseline");
            test.SetOffsets(0, previous, 0, 80);
            Check(test.SuggestedSongMs == previous + error, "visual edits preserve timing evidence");
            test.SetOffsets(0, previous + error, 0, 80);
            Check(test.SuggestedSongMs == null, "old samples cannot correct the same error again");
        }
    }
}
