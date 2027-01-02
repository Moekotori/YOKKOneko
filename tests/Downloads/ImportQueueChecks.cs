using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Downloads;

// Exercise the real download queue, HTTP reader, disk store, persisted selection and cached reopen together.
internal static class ImportQueueChecks
{
    public static async Task Run(string directory, byte[] osu, byte[] bms, byte[] pack,
        Func<string, string, byte[]> package)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var token = timeout.Token;
        using var server = new LocalDownloadServer();
        var store = new DownloadedCharts(directory);
        var service = new ChartDownloads(server.Feed, store);
        var queue = new DownloadQueue(service);
        string prior = Directory.CreateDirectory(Path.Combine(directory, "Mine")).FullName;
        var initial = new LibrarySources([prior], prior, "previous");
        initial.Save(directory);
        string previous = Path.Combine(prior, "previous.qp");
        File.WriteAllBytes(previous, package("previous.qua", GameChecks.Quaver.Replace("Local Quaver", "Previous")));
        using (var mounted = await MountedSongs.OpenAsync(directory, initial, "", token))
            Check(mounted.Read(null, token).Songs.Charts.Length == 1, "index the existing library");
        string folder = DownloadedCharts.Folder(directory);
        const string site = "https://packages.example.org/";
        (ChartFormat Format, ChartListing Listing, string Path, byte[] Content)[] cases =
        [
            (ChartFormat.OsuMania, ChartListing.Default, "set.osz", osu),
            (ChartFormat.Bms, ChartListing.Default, "beat.zip", bms),
            (ChartFormat.Bms, ChartListing.Pms, "nine.zip", package("map.pms", PmsChecks.Chart)),
            (ChartFormat.Quaver, ChartListing.Default, "bad.qp", "not a map"u8.ToArray()),
            (ChartFormat.Quaver, ChartListing.Default, "quaver.qp", package("test.qua", GameChecks.Quaver)),
            (ChartFormat.Etterna, ChartListing.Default, "etterna.smzip", package("one.sm", GameChecks.Simfile)),
            (ChartFormat.Etterna, ChartListing.StepMania, "step.zip", package("step.sm", StepManiaChecks.Simfile)),
            (ChartFormat.Malody, ChartListing.Default, "key.mcz", package("test.mc", GameChecks.Malody)),
            (ChartFormat.OsuMania, ChartListing.OsuPacks, "collection.zip", pack)
        ];
        var saved = new List<(ChartOffer Offer, SavedChart Song, LibrarySources State)>();
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.Saved += (job, song) => saved.Add((job.Item, song, LibrarySources.Read(directory)));
        queue.Changed += () =>
        {
            if (queue.Jobs.All(job => job.Problem != "")) idle.TrySetResult();
        };
        // Don't serve the first request until the other sources have been queued.
        foreach (var test in cases)
        {
            var page = await service.SearchAsync(test.Format, site + test.Path, 0, token, test.Listing);
            Check(queue.Enqueue(page.Items.Single(), ""), "enqueue " + test.Path);
        }
        foreach (var test in cases)
        {
            await server.Respond("/" + test.Path, async stream =>
            {
                var headers = $"HTTP/1.1 200 OK\r\nContent-Length: {test.Content.Length}\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(headers), token);
                await stream.WriteAsync(test.Content, token);
            }, token);
        }
        await idle.Task.WaitAsync(token);
        Check(queue.Jobs.ToArray() is [{ Problem: "archive" }] && saved.Count == cases.Length - 1,
            "bad package isolated without blocking subsequent jobs");
        foreach (var (offer, song, state) in saved)
        {
            Check(state.Roots.SequenceEqual([prior, folder]) && state.Active == LibrarySources.All && state.Focus == song.Identity,
                "persistent focus before Saved for " + offer.Game);
            var path = Directory.GetFiles(Path.Combine(folder, offer.PackageKey)).Single();
            Check(File.ReadAllBytes(path).SequenceEqual(cases.Single(c => site + c.Path == offer.File!.AbsoluteUri).Content),
                "exact bytes for " + offer.Game);
        }
        Check(!Directory.EnumerateFiles(Path.Combine(directory, "incoming")).Any(), "staging clean");
        var restore = LibrarySources.Read(directory);
        using var library = await MountedSongs.OpenAsync(directory, restore, "", token, LibraryOpenMode.Browse);
        var snapshot = library.Read(restore.Focus, token, TimeSpan.FromSeconds(2));
        Check(!library.ShowingBatch && snapshot.Songs.Charts.Length == 11 && snapshot.Focus >= 0 &&
            snapshot.Songs.Charts.Any(chart => chart.File.Path == previous) &&
            SongHistory.Identity(snapshot.Songs.Charts[snapshot.Focus]) == saved[^1].Song.Identity,
            "existing chart and ten downloads available together before background verification");
        foreach (var chart in snapshot.Songs.Charts)
        {
            using var files = PlayFiles.Open(chart, token, storyboard: false);
            Check(files.Chart.Count > 0 && File.Exists(files.AudioPath), "open " + chart.FormatName);
        }
        Console.WriteLine("Local HTTPS -> automatic import: " + string.Join(", ", saved.Select(row => row.Offer.Game)) +
            ". 8 packages, 10 playable difficulties, 1 invalid file rejected.");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Auto-import: " + message);
    }
}
