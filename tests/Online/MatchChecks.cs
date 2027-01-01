using System.Security.Cryptography;
using YokkoNeko.Core.Mods;
using YokkoNeko.Import;
using YokkoNeko.Online;
using YokkoNeko.Runtime.Online;

internal static class MatchChecks
{
    internal static byte[] Install(string directory)
    {
        var bytes = "#TITLE Scratch\n#BPM 120\n#00111:01\n#00116:0001\n#00219:01"u8.ToArray();
        File.WriteAllBytes(Path.Combine(directory, "scratch.bme"), bytes);
        return bytes;
    }

    private static async Task Reject(Task request, string code)
    {
        try { await request; throw new Exception("Expected " + code); }
        catch (OnlineException e) when (e.Message == code) { }
    }

    internal static async Task Run(OnlineClient host, OnlineClient guest, MatchRules setup, byte[] bytes, Action advance)
    {
        foreach (var drill in OsuManiaModParityCatalog.Drills)
        {
            var rules = setup with { Mods = ManiaModConfigurationCodec.Capture(new([drill.Id])) };
            await Reject(host.UpdateRoom("create", rules, default), "rules");
            await Reject(host.ReadBoard(rules, default), "rules");
            await Reject(host.Submit(new(rules, []), default), "rules");
        }
        await Reject(host.ReadBoard(setup with { AutoScratch = true }, default), "rules");
        var manual = setup with { Chart = Convert.ToHexString(SHA256.HashData(bytes)) + "-0" };
        var auto = manual with { AutoScratch = true };
        await host.UpdateRoom("create", auto, default);
        string code = host.Room!.Code;
        await Reject(guest.UpdateRoom("join", manual, default, code), "mismatch");
        await guest.UpdateRoom("join", auto, default, code);
        await Reject(guest.UpdateRoom("ready", manual, default), "mismatch");
        await guest.UpdateRoom("ready", auto, default);
        await host.UpdateRoom("ready", auto, default);
        advance();
        var chart = ChartReader.ReadPlayable(bytes, ".bme", 0, autoScratch: true);
        var trace = ManiaBeatmapModTransformer.AutoInputs(chart, ManiaModSet.Empty, auto.Judge);
        var board = await host.Submit(new(auto, trace, code, host.Room!.Round), default);
        if (board.Result?.Accuracy != 1 || !board.Rules.Contains("AUTO-SCR") ||
            (await host.ReadBoard(manual, default)).Rows.Length != 0) throw new Exception("BMS automatic standings");
        await host.UpdateRoom("leave", null, default);
        await guest.UpdateRoom("leave", null, default);
        var original = ChartReader.ReadPlayable(bytes, ".bme", 0);
        var input = ManiaBeatmapModTransformer.AutoInputs(original, ManiaModSet.Empty, manual.Judge);
        var other = await guest.Submit(new(manual, input), default);
        if (other.Result?.Accuracy != 1 || (await host.ReadBoard(auto, default)).Rows.Length != 1)
            throw new Exception("BMS manual standings");
        Console.WriteLine("Practice restrictions and separate BMS scratch rooms, traces and boards passed");
    }
}
