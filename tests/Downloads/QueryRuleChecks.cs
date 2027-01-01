using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

internal static class QueryRuleChecks
{
    public static async Task Run(ChartDownloads service, Fixture mock)
    {
        const ChartFormat osu = ChartFormat.OsuMania, bms = ChartFormat.Bms;
        const string combined = "曲名=\"Blue Signal\" 艺人=Wave 谱师:Neko 4K diff=Hard|Expert " +
            "source=series tags=stream -remix ln>=25% 时长=1:10-2:30 installed=yes";
        var query = ChartQuery.Parse(osu, combined);
        Check(query.Problem == "" && query.Filtered && query.SearchKeyword == "Blue Signal" &&
            query.Length == new ChartRange(70, 150) && ChartQuery.Parse(osu, query.Compose()) == query,
            "quoted values, aliases, mm:ss, alternative names and canonical round trip");

        mock.Content = () => new StringContent("""
            [{"id":103,"artist_unicode":"浪","artist":"Wave","title":"Blue Signal","title_unicode":"蓝色信号",
              "creator":"Neko","source":"Series","tags":"stream 4k","beatmaps":[
              {"mode":"mania","cs":4,"id":201,"version":"Hard","total_length":129,"count_circles":100,"count_sliders":0},
              {"mode":"mania","cs":4,"id":202,"version":"Easy","total_length":129,"count_circles":50,"count_sliders":50},
              {"mode":"mania","cs":4,"id":203,"version":"Expert","total_length":150,"count_circles":75,"count_sliders":25},
              {"mode":"mania","cs":4,"id":204,"version":"Expert","total_length":151,"count_circles":20,"count_sliders":80},
              {"mode":"mania","cs":4,"id":205,"version":"Hard","total_length":129,"count_circles":100}]},
             {"id":987,"title":"Blue Signal Remix","artist":"Wave","creator":"Neko","source":"Series",
              "tags":"stream","beatmaps":[{"mode":"mania","cs":4,"id":206,"version":"Hard","total_length":88,
              "count_circles":30,"count_sliders":70}]}]
            """);
        async Task<ChartOffer[]> Search(string value) => (await service.SearchAsync(osu, value, 0, default)).Items;
        var found = (await Search(combined)).Single();
        Check(found is { Installed: true, Filtered: true, Title: "蓝色信号", Difficulties: [{ Id: 203 }] } &&
            Uri.UnescapeDataString(mock.Last.Query).EndsWith("q=Blue Signal cs=4"),
            "only keywords sent to site, all difficulty rules on one map, both title scripts searchable");
        Check((await Search("diff=Hard ln>=25 title==\"Blue Signal\"")).Length == 0 &&
            (await Search("ln=0 4k")).Single().Difficulties is [{ Id: 201 }] &&
            (await Search("title=Blue installed!=yes")).Single().SetId == 987 &&
            (await Search("\"Blue Signal\" title!=remix")).Single().SetId == 103,
            "missing LN counts are unknown, zero is a value, exact, negative and installed filters");
        int before = mock.Calls;
        foreach (var text in new[] { "title=\"unterminated", "title=\"\"", "mapper=|A", "ln>100", "ln=-2",
            "length=1:67", "length=1:1", "length=1:70..3:00", "installed=yes installed=no", "songs>5",
            "https://example.org/map.osz?token=a=b artist=demo", "title=https://example.org/file.osz" })
        {
            try { await Search(text); throw new Exception("Accepted invalid rule: " + text); }
            catch (DownloadException) { }
        }
        Check(mock.Calls == before, "reject invalid filters and private links before sending a request");

        mock.Content = () => new StringContent("""
            [{"bms":{"id":"a","title":"Forest"},"artist":"Rain","genre":"House","playlevel":9,
              "laneType":"B_7K","packType":"INCLUDED","difficulty":"HYPER","file":{"extension":".bme","name":"h.bme"}},
             {"bms":{"id":"a","title":"Forest"},"artist":"Rain","genre":"House","playlevel":11,
              "laneType":"B_7K","packType":"INCLUDED","difficulty":"ANOTHER","file":{"extension":".bme","name":"a.bme"}}]
            """);
        var work = await service.SearchAsync(bms, "曲名=Forest genre=house diff=hyper ext=bme level>=8", 0, default);
        Check(work.Items.Single().Difficulties is [{ Name: "h.bme" }] && mock.Last.Query.Contains("q=Forest"),
            "BMS file, genre and difficulty caption");
        Console.WriteLine("Search: text fields, alternatives, exclusions, cross-script matches, time, LN and installed passed.");
    }

    private static void Check(bool condition, string test)
    {
        if (!condition) throw new Exception("Search: " + test);
    }
}
