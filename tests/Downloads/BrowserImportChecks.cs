using System.Security.Cryptography;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

// No real browser or account. Simulate a browser renaming a finished download into a private folder.
internal static class BrowserImportChecks
{
    public static async Task Run(string directory, Func<string, string, byte[]> package)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token = timeout.Token;
        string folder = Directory.CreateDirectory(Path.Combine(directory, "browser downloads")).FullName;
        string profile = Path.Combine(directory, "player");
        var mock = new Fixture();
        using var feed = new ChartFeed(mock);
        var store = new DownloadedCharts(profile);
        var visits = new List<Uri>();
        byte[] qp = package("test.qua", GameChecks.Quaver);
        byte[] other = package("test.qua", GameChecks.Quaver.Replace("103", "603").Replace("404", "604"));
        byte[] pms = package("chart.pms", PmsChecks.Chart);
        File.WriteAllBytes(Path.Combine(folder, "existing.qp"), qp);
        void Finish(string name, byte[] data)
        {
            string path = Path.Combine(folder, name);
            File.WriteAllBytes(path + ".part", data);
            File.Move(path + ".part", path);
        }

        var browser = new BrowserPackages(folder, (address, _) =>
        {
            visits.Add(address);
            if (address.Host == "quavergame.com")
            {
                Finish("other.qp", other);
                Finish("download (1).qp", qp);
            }
            else
            {
                Finish("same-name.zip", package("chart.pms", PmsChecks.Chart.Replace("Nine", "Unrelated")));
                Finish("nine.zip", pms);
            }
            return Task.FromResult(true);
        });
        var service = new ChartDownloads(feed, store, browser);
        mock.Content = () => new StringContent("{\"mapset\":" + GameChecks.Set + "}");
        var set = (await service.SearchAsync(ChartFormat.Quaver, "103", 0, token)).Items.Single();
        Check(set.ViaBrowser && !(await service.SearchAsync(ChartFormat.Quaver, "https://example.org/file.qp", 0, token))
            .Items.Single().ViaBrowser, "official login and direct file paths");
        var saved = await service.InstallAsync(set.SelectDifficulty(0), _ => { }, token);
        Check(visits.Single().AbsoluteUri == "https://quavergame.com/download/mapset/103" && mock.Calls == 1 &&
            LibrarySources.Read(profile).Focus == saved.Identity && (await service.InstallAsync(set, _ => { }, token)).Existing &&
            visits.Count == 1, "Quaver login handoff, focus and local reuse");
        Check(Exact(qp, "*.qp") && File.Exists(Path.Combine(folder, "download (1).qp")), "keep browser originals");

        string delayed = Path.Combine(folder, "in-place.qp");
        var writes = Task.CompletedTask;
        async Task CompleteLater()
        {
            await Task.Delay(90, token);
            await using var append = new FileStream(delayed, FileMode.Append);
            await append.WriteAsync(qp.AsMemory(5), token);
        }
        var inPlace = new BrowserPackages(folder, (_, _) =>
        {
            File.SetLastWriteTimeUtc(Path.Combine(folder, "existing.qp"), DateTime.UtcNow);
            File.WriteAllBytes(delayed, qp[..5]);
            writes = CompleteLater();
            return Task.FromResult(true);
        });
        using var received = new MemoryStream();
        await inPlace.CopyAsync(set, received, token);
        Check(writes.IsCompleted && received.ToArray().SequenceEqual(qp), "ignore existing QP edits and wait for final bytes");
        await writes;

        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(PmsChecks.Chart))).ToLowerInvariant();
        mock.Content = () => new StringContent("""[{"id":"nine","title":"Nine"}]""");
        var page = (await service.SearchAsync(ChartFormat.Bms, "", 0, token)).Items.Single();
        Check(!page.CanDownload && !page.ViaBrowser, "a bare page has no identifiable package yet");
        mock.Content = () => new StringContent($$$"""
            [{"bms":{"id":"nine","title":"Nine"},"laneType":"P_9K","packType":"INCLUDED","playlevel":40,
              "file":{"name":"subfolder/chart.pms","extension":".pms","hashSha256":"{{{digest}}}"}}]
            """);
        var nine = (await service.SearchAsync(ChartFormat.Bms, "", 0, token, ChartListing.Pms)).Items.Single();
        Check((await service.ContentsAsync(page, token)).ViaBrowser, "work details identify a browser-only download");
        mock.Content = () => mock.Last.Host == "api.bmssearch.net"
            ? new StringContent("""{"id":"nine","downloads":[{"url":"https://drive.google.com/file/d/nine/view?resourcekey=keep"}]}""")
            : new StringContent("Confirm", Encoding.UTF8, "text/html");
        var queue = new DownloadQueue(service);
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Changed += () => { if (queue.Jobs.All(j => j.Problem.Length > 0)) idle.TrySetResult(); };
        Check(queue.Enqueue(nine, ""), "enqueue PMS");
        await idle.Task.WaitAsync(token);
        var failure = queue.Jobs.Single();
        Check(failure.Problem == "webpage" && queue.BrowserRetry(failure) && visits.Count == 1 &&
            !store.Contains(nine), "browser confirmation is explicit and HTML is never installed");
        idle = new(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Retry(failure.Key, "");
        await idle.Task.WaitAsync(token);
        Check(!queue.Jobs.Any() && visits.Last().AbsoluteUri == "https://drive.google.com/uc?export=download&id=nine&resourcekey=keep" &&
            Exact(pms, "*.zip") && LibrarySources.Read(profile).Focus != saved.Identity, "only the exact PMS ZIP matches");
        mock.Content = () => new StringContent("""[{"id":"nine","title":"Nine"}]""");
        var local = (await service.SearchAsync(ChartFormat.Bms, "", 0, token)).Items.Single();
        Check(local.Installed && (await service.InstallAsync(local, _ => { }, token)).Existing && visits.Count == 2,
            "a previously imported work opens even when the list has no direct link");

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var canceled = new BrowserPackages(folder, (_, _) => { cancel.Cancel(); return Task.FromResult(true); });
        var another = new ChartDownloads(feed, new DownloadedCharts(Path.Combine(directory, "cancel")), canceled);
        try
        {
            await another.InstallAsync(set, _ => { }, cancel.Token);
            throw new Exception("Browser import: cancellation ignored");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        Check(!Directory.Exists(DownloadedCharts.Folder(Path.Combine(directory, "cancel"))) &&
            LibrarySources.Read(Path.Combine(directory, "cancel")).Roots.Length == 0, "cancel leaves no source");
        Console.WriteLine("Browser handoff: QP, PMS confirmation, unrelated files, original retention and cancellation passed.");

        bool Exact(byte[] data, string pattern) => File.ReadAllBytes(Directory.GetFiles(
            DownloadedCharts.Folder(profile), pattern, SearchOption.AllDirectories).Single()).SequenceEqual(data);
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Browser import: " + message);
    }
}
