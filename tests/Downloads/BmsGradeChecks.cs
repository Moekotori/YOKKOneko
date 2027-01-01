using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

internal static class BmsGradeChecks
{
    public static async Task Run(string root, Func<string, bool, byte[]> package)
    {
        const string first = "#TITLE Sea\n#BPM 150\n#RANK 3\n#WAV01 sound.wav\n#00016:01\n#00119:01\n";
        string last = first.Replace("RANK 3", "RANK 1").Replace("00119", "00219");
        static string Md5(string text) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        var one = new BmsCourseSong("Sea", Md5(first));
        var two = new BmsCourseSong("Sea", Md5(last), "work",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(last))));
        var byHash = BmsGradeDownloads.Offer(one, 0);
        var byWork = BmsGradeDownloads.Offer(two, 7);
        var difference = two with { Difference = true };
        if (BmsGradeDownloads.Offer(difference, 7).CanDownload ||
            BmsGradeDownloads.PatternPage(difference).AbsolutePath != "/patterns/" + two.Sha256.ToLowerInvariant())
            throw new Exception("Separate chart must link to its pattern instead of queuing its parent ZIP");
        if (byHash.KeyLabel == "0K" || byHash.PackageKey != "bms-" + one.Hash ||
            byWork.PendingBmsId != "work" || byHash.PackageKey == byWork.PackageKey)
            throw new Exception("BMS grade request identity");

        var mock = new Fixture();
        using var feed = new ChartFeed(mock);
        var store = new DownloadedCharts(root);
        var downloads = new ChartDownloads(feed, store);
        string type = "ADDITIONAL";
        byte[] zip = package(last, true);
        mock.Content = () => mock.Last.AbsolutePath switch
        {
            var path when path == "/v1/patterns/" + one.Hash => new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { file = new { hashMd5 = one.Hash }, packType = type, bms = new { id = "work" } })),
            "/v1/bmses/work" => new StringContent("""{"id":"work","downloads":[{"url":"https://example.org/grade.zip"}]}"""),
            "/grade.zip" => new ByteArrayContent(zip),
            _ => throw new Exception("Unexpected BMS address " + mock.Last)
        };
        Task<SavedChart> Install(ChartOffer item) => downloads.InstallAsync(item, _ => { }, default);
        async Task Reject(ChartOffer item, string problem)
        {
            try { await Install(item); throw new Exception("Accepted " + problem); }
            catch (DownloadException e) when (e.Message == problem) { }
            if (store.Contains(item)) throw new Exception("Registered an incomplete BMS ZIP");
        }
        await Reject(byHash, "bms_difference");
        if (mock.Calls != 1) throw new Exception("Downloaded an unrelated archive for a sabun");
        type = "INCLUDED";
        await Reject(byHash, "no_bms"); // Same title, wrong chart.
        zip = package(first, false);
        await Reject(byHash, "no_bms");
        zip = package(first, true);
        var both = byWork with { Difficulties = [.. byWork.Difficulties, .. byHash.Difficulties] };
        await Reject(both, "pack_incomplete");
        using var output = new MemoryStream();
        output.Write(zip);
        using (var archive = new ZipArchive(output, ZipArchiveMode.Update, true))
        using (var entry = archive.CreateEntry("set/last.bme").Open())
            entry.Write(Encoding.UTF8.GetBytes(last));
        var saved = await DownloadPair(store, byHash, zip, both, output.ToArray());
        int requests = mock.Calls;
        if (!(await Install(byHash)).Existing || !(await Install(both)).Existing || mock.Calls != requests)
            throw new Exception("MD5 and SHA-256 package reuse");
        using var mounted = await MountedSongs.OpenAsync(root, LibrarySources.Read(root), "");
        var charts = mounted.Read(saved.Identity).Songs.Charts;
        var directory = new DanDirectory(charts, JudgeStyle.OsuStable, local:
            [new("BMS · Test", "A", [one, two]), new("BMS · Test", "B", [two, one, two])]);
        var courses = directory.Bms.Playable;
        if (courses.Length != 2 || courses[0].Rules.ClearKey == courses[1].Rules.ClearKey ||
            directory.Bms.Missing("", -1, "BMS · Test").Length != 0)
            throw new Exception("Ordered BMS grade recognition after registration");
        var progress = new DanProgress(directory, new SongHistory(root));
        var start = progress.Start(courses[0], 1, false, ManiaModSet.Empty);
        var practice = progress.Start(courses[0], 1, true, ManiaModSet.Empty);
        if (start.Challenge.Run is not { Stage: 1, Gauge: 1 } || start.Challenge.Rules.BmsRank != 3 ||
            practice.Challenge.Run != null || practice.Practice == null || practice.Challenge.Rules.BmsRank != 1)
            throw new Exception("BMS stage selection, practice and per-song judgement");
        foreach (var slot in courses[0].Tracks)
        {
            using var opened = PlayFiles.Open(charts[slot.Index], default, storyboard: false);
            if (opened.Chart.Count != 2) throw new Exception("BMS course is not playable");
        }
        Console.WriteLine("BMS HTTPS pair, digest checks, partial ZIP, registration, practice and playback passed.");
    }

    private static async Task<SavedChart> DownloadPair(DownloadedCharts store, ChartOffer pattern, byte[] first,
        ChartOffer work, byte[] second)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var server = new LocalDownloadServer();
        var token = limit.Token;
        var queue = new DownloadQueue(new ChartDownloads(server.Feed, store));
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        List<SavedChart> saved = [];
        queue.Saved += (_, song) => saved.Add(song);
        queue.Changed += () =>
        {
            if (queue.Jobs.All(j => j.Problem != "")) idle.TrySetResult();
        };
        if (queue.EnqueueBatch([pattern, pattern], "") || queue.Jobs.Any() ||
            !queue.EnqueueBatch([pattern, work], "") || queue.EnqueueBatch([work], ""))
            throw new Exception("BMS batch reservation");
        Task Reply(string path, byte[] bytes) => server.Respond(path, async stream =>
        {
            string header = $"HTTP/1.1 200 OK\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(header), token);
            await stream.WriteAsync(bytes, token);
        }, token);
        await Reply("/v1/patterns/" + pattern.PendingBmsHash, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            new { file = new { hashMd5 = pattern.PendingBmsHash }, packType = "INCLUDED", bms = new { id = "first" } }));
        foreach (var (name, bytes) in new[] { ("first", first), ("work", second) })
        {
            await Reply("/v1/bmses/" + name, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
                new { id = name, downloads = new[] { new { url = $"https://example.org/{name}.zip" } } }));
            await Reply("/" + name + ".zip", bytes);
        }
        await idle.Task.WaitAsync(token);
        if (saved.Count != 2 || saved.Any(s => s.Existing) || queue.Jobs.Any())
            throw new Exception("BMS grade queue did not import both packages");
        return saved[0];
    }
}
