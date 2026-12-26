using System.Net;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

internal static class MirrorChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    public static async Task Run(string root, ChartOffer osu, ChartOffer pending, byte[] osz, byte[] zip)
    {
        var mock = new Responses();
        using var feed = new ChartFeed(mock);
        ChartDownloads Service(string name) => new(feed, new DownloadedCharts(Path.Combine(root, name)));
        var progress = new List<TransferProgress>();
        var automatic = Service("automatic");
        var endpoints = new Dictionary<string, string>
        {
            ["Sayobot"] = "https://dl.sayobot.cn/beatmaps/download/full/103",
            ["Beatconnect"] = "https://beatconnect.io/b/103",
            ["Mino"] = "https://catboy.best/d/103",
            ["osu.direct"] = "https://osu.direct/api/d/103",
            ["Nerinyan"] = "https://api.nerinyan.moe/d/103"
        };
        Check(endpoints.Keys.SequenceEqual(OsuMirrors.Names), "mirror names and automatic order");
        mock.Next = url => url.Host switch
        {
            "dl.sayobot.cn" => new(HttpStatusCode.ServiceUnavailable),
            "beatconnect.io" => throw new TaskCanceledException("upstream timeout"),
            "catboy.best" => File(zip), // Valid archive for the wrong format.
            "osu.direct" => new(HttpStatusCode.TooManyRequests),
            "api.nerinyan.moe" => File(osz),
            _ => throw new Exception("Unexpected mirror")
        };
        var saved = await automatic.InstallAsync(osu.SelectDifficulty(0), progress.Add, default);
        Check(!saved.Existing && mock.Urls.Select(u => u.AbsoluteUri).SequenceEqual(endpoints.Values) &&
            progress.Where(p => !p.Checking && p.Received == 0).Select(p => p.Source).SequenceEqual(OsuMirrors.Names)
            && progress.Last() is { Checking: true, Source: "Nerinyan" }, "mirror sequence and validation");
        Check((await automatic.InstallAsync(osu, _ => { }, default, "Mino")).Existing && mock.Urls.Count == endpoints.Count,
            "switching mirrors must reuse installed content");
        Check(!Directory.EnumerateFiles(Path.Combine(root, "automatic", "incoming")).Any(), "staging cleanup");

        mock.Next = _ => File(osz);
        foreach (var (name, endpoint) in endpoints)
        {
            mock.Urls.Clear();
            progress.Clear();
            var result = await Service("pinned-" + name).InstallAsync(osu.SelectDifficulty(0), progress.Add, default, name);
            Check(!result.Existing && result.Identity == saved.Identity && mock.Urls.Single().AbsoluteUri == endpoint &&
                progress.All(p => p.Source == name), "pinned provider: " + name);
        }

        mock.Urls.Clear();
        mock.Next = _ => new(HttpStatusCode.NotFound);
        try
        {
            await Service("manual").InstallAsync(osu, _ => { }, default, "Mino");
            throw new Exception("Expected missing set");
        }
        catch (DownloadException e) when (e.Message == "unavailable") { }
        Check(mock.Urls.Single().Host == "catboy.best", "manual pin must not try other mirrors");
        mock.Urls.Clear();
        mock.Next = _ => new(HttpStatusCode.Forbidden);
        try
        {
            await Service("forbidden").InstallAsync(osu, _ => { }, default);
            throw new Exception("Expected restricted package");
        }
        catch (DownloadException e) when (e.Message == "unavailable") { }
        Check(mock.Urls.Count == 1, "do not retry denied access");

        mock.Urls.Clear();
        mock.Next = _ => File(osz);
        using var cancel = new CancellationTokenSource();
        try
        {
            await Service("cancel").InstallAsync(osu, p => { if (p.Received > 0) cancel.Cancel(); }, cancel.Token);
            throw new Exception("Expected cancellation");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        Check(mock.Urls.Count == 1, "do not fail over after cancel");

        mock.Urls.Clear();
        mock.Next = u => u.Host switch
        {
            "api.bmssearch.net" => new(HttpStatusCode.OK) { Content = new StringContent("""
                {"id":"levels","downloads":[{"url":"https://localhost/file.zip"},
                 {"url":"https://a.example.org/original.zip"},{"url":"https://a.example.org/original.zip"},
                 {"url":"https://b.example.org/backup.zip"}]}
                """) },
            "a.example.org" => File([80, 75, 3, 4, 7, 9]),
            "b.example.org" => File(zip),
            _ => throw new Exception("Unexpected host")
        };
        var bms = Service("authors");
        await bms.InstallAsync(pending, _ => { }, default, "Mino");
        Check((await bms.InstallAsync(pending, _ => { }, default)).Existing &&
            mock.Urls.Select(u => u.Host).SequenceEqual(["api.bmssearch.net", "a.example.org", "b.example.org"]),
            "resolve BMS only once, skip unsafe or duplicate URLs and recover from a truncated ZIP");
        await LocalTransferChecks.Run(root, osu.SelectDifficulty(0), osz);
        Console.WriteLine("Mirrors: five pins, automatic, cancellation, staging, BMS links and local reuse passed.");
    }

    private static HttpResponseMessage File(byte[] data) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(data) };

    private sealed class Responses : HttpMessageHandler
    {
        public readonly List<Uri> Urls = [];
        public Func<Uri, HttpResponseMessage> Next = null!;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Urls.Add(request.RequestUri!);
            return Task.FromResult(Next(request.RequestUri!));
        }
    }
}
