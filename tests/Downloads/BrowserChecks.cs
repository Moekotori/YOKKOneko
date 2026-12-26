using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

internal static class BrowserChecks
{
    public static async Task Run(ChartDownloads service, Fixture mock)
    {
        const ChartFormat osu = ChartFormat.OsuMania, bms = ChartFormat.Bms;
        mock.Content = () => Json(Enumerable.Range(1, 37).Select(i => new
        {
            id = i,
            beatmaps = new[] { new { mode = "mania", cs = i < 3 ? 7 : 4 } },
            nsfw = i == 4,
            covers = new { card = $"https://assets.ppy.sh/beatmaps/{(i == 5 ? 6 : i)}/covers/card.jpg" }
        }));
        var page = await service.SearchAsync(osu, "key=4", 36, default);
        if (page.Next != 70 || page.Items.Length != 32 || page.Items.Last().SetId != 34 ||
            !mock.Last.Query.Contains("offset=36"))
            throw new Exception("Next page must advance by the number of consumed upstream rows.");
        if (page.Items[0].Thumbnail?.AbsolutePath != "/beatmaps/3/covers/card.jpg" ||
            page.Items[1].Thumbnail != null || page.Items[2].Thumbnail != null)
            throw new Exception("Exclude sensitive listings and mismatched covers.");

        mock.Content = () => Json(new[] { "Example-_01", "a/b?cdefghi" }.Select((id, i) => new
        {
            id = $"sample{i}", previews = new[] { new { service = "YOUTUBE", parameter = id } }
        }));
        var works = (await service.SearchAsync(bms, "", 0, default)).Items;
        if (works[0].Thumbnail?.AbsoluteUri != "https://i.ytimg.com/vi/Example-_01/mqdefault.jpg" ||
            works[1].Thumbnail != null)
            throw new Exception("Only a valid preview ID may yield a BMS thumbnail.");

        int calls = mock.Calls;
        mock.Content = () => Json(Enumerable.Range(0, 100).Select(i => new
        {
            bms = new { id = mock.Last.Query.Contains("offset=100") ? $"w{i}" : "w0" },
            laneType = "B_7K", packType = "INCLUDED", playlevel = 8, file = new { extension = ".bms" }
        }));
        var grouped = await service.SearchAsync(bms, "key=7 level=8", 0, default);
        if (mock.Calls != calls + 2 || grouped.Next != 132 || grouped.Items.Length != 32 ||
            grouped.Items[0].Difficulties.Length != 101 || grouped.Items[^1].PendingBmsId != "w31")
            throw new Exception("Keep a single work across batches and resume at the first unconsumed row.");
    }

    private static StringContent Json<T>(T data) => new(JsonSerializer.Serialize(data));
}
