using System.Net;
using YokkoNeko.Core;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

internal static class OsuSearchChecks
{
    public static async Task Run()
    {
        var handler = new DirectoryHandler();
        using var feed = new ChartFeed(handler);
        var query = ChartQuery.Parse(ChartFormat.OsuMania, "a fool moon");
        var page = await feed.SearchAsync(query, 0, default);
        Check(handler.Requests.Count == 2 && handler.Requests[0].Host == "catboy.best" &&
            handler.Requests[1].Host == "mirror.hinamizawa.ai" &&
            handler.Requests[1].Query == "?mode=3&amount=40&offset=0&q=a%20fool%20moon" &&
            page.Items.Length == 32 && page.Next == 32, "403 switches directory");

        handler.Json = "[]";
        var last = await feed.SearchAsync(query, page.Next, default);
        Check(handler.Requests.Count == 3 && handler.Requests[2].Host == "mirror.hinamizawa.ai" &&
            handler.Requests[2].Query.Contains("offset=32") && last.Next == -1, "continue on same directory");
        await feed.SearchAsync(query, 0, default);
        Check(handler.Requests.Count == 4, "empty search is not a service failure");

        handler.Json = """
            [{"id":1,"status":"ranked","beatmaps":[{"mode":"mania","cs":4,"difficulty_rating":2},
              {"mode":"mania","cs":6,"difficulty_rating":4}]},
             {"id":2,"status":"ranked","beatmaps":[{"mode":"mania","cs":4,"difficulty_rating":4}]},
             {"id":3,"status":"loved","beatmaps":[{"mode":"mania","cs":4,"difficulty_rating":4}]}]
            """;
        var filtered = ChartQuery.Parse(ChartFormat.OsuMania, "a fool moon status=ranked 4K stars>=3");
        var result = await feed.SearchAsync(filtered, 0, default);
        Check(result.Items is [{ SetId: 2 }] && handler.Requests[^1].Query.EndsWith("&status=1&q=a%20fool%20moon"),
            "apply key and rating to one difficulty, keep Mino syntax out of hinai");

        using var cancel = new CancellationTokenSource();
        handler.Cancel = cancel;
        int before = handler.Requests.Count;
        try { await feed.SearchAsync(query, 0, cancel.Token); throw new Exception("Expected cancellation"); }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        Check(handler.Requests.Count == before + 1, "cancellation stops fallback");
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("osu! search: " + name);
    }

    private sealed class DirectoryHandler : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        public string Json = System.Text.Json.JsonSerializer.Serialize(Enumerable.Range(1, 40)
            .Select(id => new { id, beatmaps = new[] { new { mode = "mania", cs = 4 } } }));
        public CancellationTokenSource? Cancel;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var url = request.RequestUri!;
            Requests.Add(url);
            Cancel?.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(url.Host == "catboy.best"
                ? new HttpResponseMessage(HttpStatusCode.Forbidden)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json) });
        }
    }
}
