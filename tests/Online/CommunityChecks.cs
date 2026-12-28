using System.Security.Cryptography;
using YokkoNeko.Core.Mods;
using YokkoNeko.Import;
using YokkoNeko.Core.Play;
using YokkoNeko.Online;
using YokkoNeko.Runtime.Online;

internal static class CommunityChecks
{
    private static async Task Reject(Func<Task> call, string expected)
    {
        try { await call(); throw new Exception("Expected " + expected); }
        catch (OnlineException e) when (e.Message == expected) { }
    }

    internal static async Task Run(OnlineClient one, OnlineClient two, MatchRules setup, PlayInput[] trace, string fixtures)
    {
        var feed = await one.Live(new("open"), default);
        var frame = new LiveFrame(4, 100, 5000, 123, .98, 12, 3, 1, [1,100,150], [1,10]);
        await one.Live(new("push", feed.Code, "Test", frame), default);
        var screen = await two.Live(new("watch", feed.Code), default);
        if (screen.Frame?.Notes.Length != 3 || screen.Frame.Down != 3 || screen.Player != one.Player)
            throw new Exception("live frame");
        await Reject(() => two.Live(new("push", feed.Code, "Bad", frame), default), "locked");
        await one.Live(new("close", feed.Code), default);
        await Reject(() => two.Live(new("watch", feed.Code), default), "no_room");

        var dates = await one.Events(new("list"), default);
        if (!dates.List.Any(e => e.Host == "")) throw new Exception("daily");
        var page = await one.Events(new("create", Title: "Mix", Charts: [setup.Chart], Attempts: 1), default);
        string key = page.List.Single().Id;
        var start = new EventRequest("start", key, Chart: setup.Chart);
        var take = await one.Events(start, default);
        await Reject(() => one.Events(start, default), "attempts");
        var submit = new EventRequest("submit", key, Chart: setup.Chart, Entry: take.Entry,
            Play: new(EventPage.Rules(setup.Chart), trace));
        await Reject(() => two.Events(submit, default), "locked");
        var board = await one.Events(submit, default);
        if (board.Scores is not [{ Finished: 1, Points: > 0 }]) throw new Exception("event best");
        await Reject(() => one.Events(submit, default), "locked");
        var daily = dates.List.First(e => e.Host == "" && e.Title == "4K");
        var details = await one.Events(new("read", daily.Id), default);
        string chart = details.Songs[0].Chart;
        var bytes = Directory.EnumerateFiles(fixtures, "*.osu").Select(File.ReadAllBytes)
            .First(data => Convert.ToHexString(MD5.HashData(data)) + "-0" == chart);
        var rules = EventPage.Rules(chart);
        var inputs = ManiaBeatmapModTransformer.AutoInputs(ChartReader.ReadMania(bytes), ManiaModSet.Empty, rules.Judge);
        var ticket = await one.Events(new("start", daily.Id, Chart: chart), default);
        await one.Events(new("submit", daily.Id, Chart: chart, Entry: ticket.Entry,
            Play: new(rules, inputs)), default);
        if ((await one.Events(new("list"), default)).Streak != 1) throw new Exception("daily streak");
        Console.WriteLine("Live invitation, queue, playlist limits, verified leaderboard and daily streak passed");
    }
}
