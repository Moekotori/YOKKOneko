using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Downloads;

internal static class PmsChecks
{
    internal const string Chart = """
        #TITLE Nine
        #BPM 120
        #PLAYER 3
        #PLAYLEVEL 40
        #WAV01 sound.wav
        #00001:01
        #00011:01
        #00112:01
        #00213:01
        #00314:01
        #00415:01
        #00522:01
        #00623:01
        #00764:0101
        #00825:01
        #00845:01
        #009E2:01
        """;

    private static void Lanes()
    {
        string single = Chart.Replace("22:", "18:").Replace("23:", "19:").Replace("64:", "56:")
            .Replace("25:", "17:").Replace("45:", "37:").Replace("E2:", "D8:");
        foreach (string text in new[] { Chart, single })
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            var meta = ChartReader.Read(bytes, ".PMS");
            var chart = ChartReader.ReadPlayable(bytes, ".pms", 0, autoScratch: true);
            Check(meta is { Keys: 9, HasScratch: false, ScratchCount: 0, HoldCount: 1, NoteCount: 10 } &&
                chart.Keys == 9 && chart.Count == 10, "fixed 9K, no scratches or dropped buttons");
            for (int i = 0; i < 9; i++) Check(chart.Lane(i)[0].StartMs == i * 2000, $"button {i + 1}");
            Check(chart.Lane(7)[0].EndMs == 15000 && chart.Lane(5)[1].Kind == NoteKind.Mine &&
                chart.Samples.KeyChanges is [{ Lane: 8, At: 16000 }], "hold, landmine and invisible sample");
        }
        Check(ChartReader.Read(Encoding.UTF8.GetBytes(Chart), ".bms")?.Keys == 10, "BMS still uses two decks");
        try
        {
            ChartReader.Read("#00016:01\n#00022:01"u8, ".pms");
            throw new Exception("Mixed 18-key channels folded onto 9 keys");
        }
        catch (InvalidDataException) { }
    }

    public static async Task Run(ChartDownloads service, Fixture mock, string folder, Func<string, string, byte[]> package)
    {
        Lanes();
        await PmsIndexChecks.Run(Chart, package);
        const ChartFormat bms = ChartFormat.Bms;
        const ChartListing pms = ChartListing.Pms;
        var buttons = ChartQuery.Parse(bms, "level=20 ext=bme").SelectKeys(9);
        Check(buttons.NineKeys && buttons.Extension == "" && buttons.SelectExtension("bme").Keys == 0 &&
            buttons.SelectExtension("bmson").Keys == 9 && buttons.SelectKeys(7).SelectExtension("pms").NineKeys &&
            buttons.SelectExtension("pms").SelectKeys(7).Extension == "", "incompatible button selections");
        Task<ChartPage> Find(string term) => service.SearchAsync(bms, term, 0, default, pms);
        var query = ChartQuery.Parse(bms, "Nine 9k ext=pms level=36-44", pms);
        Check(query.Problem == "" && ChartQuery.Parse(bms, query.Compose(), pms) == query &&
            ChartQuery.Parse(bms, "7K", pms).Problem == "pms_filters" &&
            ChartQuery.Parse(bms, "ext=bml", pms).Problem == "pms_filters" &&
            ChartQuery.Parse(bms, "7K ext=pms").Problem == "pms_filters", "fixed 9K query");
        const string rows = """
            [{"bms":{"id":"nine","title":"Nine"},"laneType":"P_9K","packType":"INCLUDED","playlevel":40,
             "file":{"extension":".pms","name":"map.pms"},"bpm":{"min":120,"max":120},"totalNotes":10},
             {"bms":{"id":"nine"},"laneType":"P_9K","packType":"INCLUDED","playlevel":42,
             "file":{"extension":".bmson","name":"extra.bmson"}},
             {"bms":{"id":"nine"},"laneType":"B_7K","packType":"INCLUDED","file":{"extension":".bme"}},
             {"bms":{"id":"nine"},"laneType":"P_18K","packType":"INCLUDED","file":{"extension":".pms"}}]
            """;
        mock.Content = () => new StringContent(rows);
        var page = await Find("");
        var item = page.Items.Single();
        Check(mock.Last.Query.Contains("laneType=P_9K") && item is { Game: "Pms", PendingBmsId: "nine", Filtered: true } &&
            item.KeyLabel == "9K" && item.RatingLabel == "Lv. 40–42", "directory groups the correct files");
        var same = (await service.SearchAsync(bms, "key=9", 0, default)).Items.Single();
        Check(same.PackageKey == item.PackageKey && same.Game == "Bms", "shared work identity");
        Check((await Find(query.Compose())).Items.Single().Difficulties is [{ Name: "map.pms" }] &&
            mock.Last.Query.Contains("fileExtension=.pms"), "file selection");
        const string work = """
            {"id":"nine","title":"Nine","downloads":[{"url":"https://example.org/nine.zip"}],
             "previews":[{"service":"YOUTUBE","parameter":"Preview_000"}]}
            """;
        mock.Content = () => new StringContent("[" + work + "]");
        var images = await service.CoversAsync(page.CoverIndex!, default);
        Check(images[item.Page!].Host == "i.ytimg.com", "cover by parent ID");
        mock.Content = () => new StringContent(mock.Last.AbsolutePath.EndsWith("/patterns") ? rows : work);
        var link = (await Find("bmssearch.net/bmses/nine")).Items.Single();
        Check(link.Game == "Pms" && link.Difficulties.Length == 2 && link.File != null, "linked work still limits to 9K");
        mock.Content = () => mock.Last.Host == "api.bmssearch.net" ? new StringContent(work)
            : new ByteArrayContent(package("map.PMS", Chart));
        var saved = await service.InstallAsync(item.SelectDifficulty(0), _ => { }, default);
        var chart = (await ChartScanner.ScanAsync(Path.Combine(folder, item.PackageKey))).Charts.Single();
        using var opened = PlayFiles.Open(chart, default);
        Check(chart.FormatName == "PMS" && opened.Chart.Keys == 9 && SongHistory.Identity(chart) == saved.Identity &&
            (await service.InstallAsync(link.SelectDifficulty(0), _ => { }, default)).Existing, "install and open selected chart");
        var direct = (await Find("https://example.org/missing.zip")).Items.Single();
        mock.Content = () => new ByteArrayContent(package("map.bms", Chart));
        try
        {
            await service.InstallAsync(direct, _ => { }, default);
            throw new Exception("Wrong key count accepted in a direct PMS package");
        }
        catch (DownloadException e) when (e.Message == "no_pms") { }
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("PMS: " + name);
    }
}
