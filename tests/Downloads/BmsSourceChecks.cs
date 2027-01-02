using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

internal static class BmsSourceChecks
{
    public static async Task Run(string root, byte[] package)
    {
        var mock = new Fixture();
        using var feed = new ChartFeed(mock);
        var store = new DownloadedCharts(root);
        var downloads = new ChartDownloads(feed, store);
        const string entry = "https://manbow.nothing.sh/event/event.cgi?action=More_def&num=17&event=103";
        mock.Content = () => new StringContent("""
            [{"id":"old","downloads":[{"url":"http://dl.dropbox.com/u/123/demo%20a.zip?key=private"}]},
             {"id":"entry","downloads":[{"url":"http://manbow.nothing.sh/event/event.cgi?event=103&num=17&action=More_def"}]},
             {"id":"retired","downloads":[{"url":"https://csport.me/test.zip"}]},
            {"id":"fake","relatedLinks":[{"url":"https://manbow.nothing.sh.fake.org/event/event.cgi?action=More_def&num=17&event=103"}]},
             {"id":"backup","downloads":[{"url":"https://example.org/stale.zip"}],
              "relatedLinks":[{"url":"https://manbow.nothing.sh/event/event.cgi?action=More_def&num=17&event=103"}]}]
            """);
        var page = await downloads.SearchAsync(ChartFormat.Bms, "", 0, default);
        ChartOffer Offer(string name) => page.Items.Single(i => i.Page!.Segments[^1] == name);
        if (mock.Calls != 1 || Offer("old").File?.AbsoluteUri != "https://dropbox.bms.ms/u/123/demo%20a.zip" ||
            !Offer("entry").CanDownload || Offer("entry").BmsEvent?.AbsoluteUri != entry || Offer("fake").CanDownload ||
            Offer("retired").CanDownload)
            throw new Exception("BMS public paths, event identity or lazy lookup");
        const string html = """
            <a href="https://bad.example.org/unrelated.zip">cover</a>
            <Th>DownLoadAddress</B></th><td colspan="3">
            <a href="https://example.org/stale.zip">old</a>
            <a href="https://localhost/file.zip">invalid</a>
            <a href="https://www.dropbox.com/scl/fi/key/test.zip?rlkey=keep&amp;dl=0">new</a></td></tr>
            <a href="https://bad.example.org/comment.zip">comment</a>
            """;
        List<string> requests = [];
        mock.Content = () =>
        {
            requests.Add(mock.Last.AbsoluteUri);
            return mock.Last.AbsoluteUri switch
            {
                "https://example.org/stale.zip" => new ByteArrayContent([80, 75, 3, 4]),
                entry => new StringContent(html, Encoding.UTF8, "text/html"),
                "https://www.dropbox.com/scl/fi/key/test.zip?rlkey=keep&dl=1" => new ByteArrayContent(package),
                _ => throw new Exception("Unexpected BMS request " + mock.Last)
            };
        };
        Task<SavedChart> Install(ChartOffer item) => downloads.InstallAsync(item, _ => { }, default);
        await Install(Offer("backup"));
        if (requests.Count != 3 || requests[1] != entry || !(await Install(Offer("backup"))).Existing || requests.Count != 3)
            throw new Exception("BMS event fallback, deduplication or reuse");
        requests.Clear();
        await Install(Offer("entry"));
        if (requests.Count != 3 || requests[0] != entry) throw new Exception("Event page only");
        var song = new BmsCourseSong("Sea", new string('a', 32), Festival: 103, Entry: 17);
        if (BmsGradeDownloads.Offer(song with { Difference = true }, 7).CanDownload ||
            BmsGradeDownloads.Offer(song with { Manual = true }, 14).CanDownload)
            throw new Exception("An event link cannot supply a separate chart");
        var grade = BmsGradeDownloads.Offer(song, 7);
        mock.Content = () => mock.Last.Host switch
        {
            "api.bmssearch.net" => new StringContent("""{"file":{"hashMd5":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},"packType":"INCLUDED"}"""),
            "manbow.nothing.sh" => new StringContent(html, Encoding.UTF8, "text/html"),
            _ => new ByteArrayContent(package)
        };
        try { await Install(grade); throw new Exception("Accepted a grade without its exact chart"); }
        catch (DownloadException e) when (e.Message == "no_bms") { }
        if (store.Contains(grade)) throw new Exception("Wrong event chart saved");
        Console.WriteLine("BMS event links, old Dropbox, source deduplication and grade checks passed.");
    }
}
