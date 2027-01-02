using System.IO.Compression;
using System.Net;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
}

static async Task Reject(Func<Task> action, string reason)
{
    try { await action(); throw new Exception("Expected rejection: " + reason); }
    catch (DownloadException ex) when (ex.Message == reason) { }
}

static byte[] Package(bool bms, bool sound = true, int keys = 4, bool multiple = false,
    string? file = null, string? chart = null, int setId = 103, bool firstMissing = false)
{
    const string bme = "#TITLE Local BMS\n#ARTIST Test\n#PLAYLEVEL 7\n#BPM 120\n#WAV01 sound.wav\n#00011:01\n#00119:01\n";
    string osu = $"""
        osu file format v14
        [General]
        AudioFilename: sound.wav
        Mode: 3
        [Metadata]
        Title:{(setId == 103 ? "Local osu!" : $"Song {setId}")}
        Artist:Test
        Creator:Test
        Version:Normal
        BeatmapSetID:{setId}
        BeatmapID:{(setId == 103 ? 765 : setId * 10)}
        [Difficulty]
        CircleSize:{keys}
        [TimingPoints]
        0,500,4,2,1,50,1,0
        [HitObjects]
        64,192,100,1,0,0:0:0:0:
        """;
    using var bytes = new MemoryStream();
    using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
    {
        string first = firstMissing ? osu.Replace("sound.wav", "missing.wav") : osu;
        using (var output = archive.CreateEntry("set/" + (file ?? (bms ? "map.bme" : "map.osu"))).Open())
            output.Write(Encoding.UTF8.GetBytes(chart ?? (bms ? bme : first)));
        if (multiple)
        {
            using var second = archive.CreateEntry("set/second.osu").Open();
            second.Write(Encoding.UTF8.GetBytes(osu.Replace("Normal", "Hard").Replace("ID:765", "ID:766")
                .Replace("CircleSize:4", "CircleSize:7")));
        }
        if (sound)
        {
            using var writer = new BinaryWriter(archive.CreateEntry("set/sound.wav").Open());
            writer.Write("RIFF"u8); writer.Write(836); writer.Write("WAVEfmt "u8); writer.Write(16);
            writer.Write((short)1); writer.Write((short)1); writer.Write(8000); writer.Write(16000);
            writer.Write((short)2); writer.Write((short)16); writer.Write("data"u8); writer.Write(800);
            writer.Write(new byte[800]);
        }
    }
    return bytes.ToArray();
}

var root = Directory.CreateTempSubdirectory("neko-downloads-");
try
{
    var mock = new Fixture();
    using var feed = new ChartFeed(mock);
    var store = new DownloadedCharts(root.FullName);
    var service = new ChartDownloads(feed, store);
    const ChartFormat osu = ChartFormat.OsuMania, bms = ChartFormat.Bms;
    Task<ChartPage> Search(ChartFormat format, string word) => service.SearchAsync(format, word, 0, default);
    Task<SavedChart> Install(ChartOffer offer) => service.InstallAsync(offer, _ => { }, default);

    var band = ChartQuery.Parse(osu, "Blue Key=4 signal stars=4");
    Check(band.Text == "Blue signal" && band.Compose() == "Blue signal key=4 stars=4" &&
        band.Matches(4, 4.00) && band.Matches(4, 4.99) && !band.Matches(4, 5) && !band.Matches(7, 4.5) &&
        !band.Matches(4, 0), "whole star bucket and mixed keywords");
    var precise = ChartQuery.Parse(osu, "7K sr>2.99 star>=3.5 stars<5");
    Check(precise.Minimum == 3.5 && precise.Maximum == 4.99 && precise.Keys == 7 &&
        ChartQuery.Parse(osu, precise.Compose()) == precise, "intersect and round trip decimal bounds");
    Check(ChartQuery.Parse(osu, "cs=4 stars=2..4.1").Matches(4, 4.1) &&
        ChartQuery.Parse(bms, "5k level=3").Matches(5, 3) &&
        !ChartQuery.Parse(bms, "key=5 lv=3").Matches(5, 4), "BMS levels and osu ranges");
    for (int k = 1; k <= 20; k++)
    {
        var rule = ChartQuery.Parse(osu, $"{k}K");
        Check(rule.Problem == "" && rule.Keys == k && !rule.NineKeys && rule.Compose() == $"key={k}",
            "mania key range and stars");
    }
    await Reject(() => Search(osu, "key=21"), "osu_keys");
    await Reject(() => Search(osu, "key=0"), "osu_keys");
    await Reject(() => Search(ChartFormat.Quaver, "key=6"), "quaver_keys");
    await Reject(() => Search(osu, "key=4 keys=7"), "osu_keys");
    await Reject(() => Search(bms, "key=4"), "bms_keys");
    await Reject(() => Search(bms, "star=3"), "bms_level");
    foreach (string invalid in new[] { "stars=6-4", "stars>5 stars<=5", "star=", "sr=NaN", "stars=1.234" })
        await Reject(() => Search(osu, invalid), "range");
    await Reject(() => Search(osu, "https://example.org/direct.osz?key=7 key=4"), "direct_filter");
    Check(mock.Calls == 0, "invalid filters not sent to directories");
    await OsuSearchChecks.Run();
    mock.Content = () => new StringContent("""
        [{"bms":{"id":"dp","title":"Double"},"laneType":"B_14K","playlevel":8,
          "packType":"INCLUDED","file":{"name":"dp.bme","extension":".bme"}}]
        """);
    Check(ChartQuery.Parse(bms, "key=10").Keys == 10 &&
        (await Search(bms, "14K")).Items.Single().Difficulties.Single().Keys == 14 &&
        mock.Last.Query.Contains("laneType=B_14K"), "BMS DP filter");
    mock.Content = () => new StringContent("""
        [{"id":103,"artist":"Artist","title":"Local","creator":"Mapper","beatmaps":[
            {"mode":"mania","id":765,"cs":4,"version":"Normal","difficulty_rating":2.4},
            {"mode":"mania","id":766,"cs":7,"version":"Hard","difficulty_rating":4.103},
            {"mode":"mania","id":767,"cs":4,"convert":true,"difficulty_rating":4.11}]},
         {"id":104,"beatmaps":[{"mode":"osu","cs":4},{"mode":"mania","cs":6,"id":1040,"version":"Normal"},{"mode":"mania","cs":21},{"mode":"mania","cs":3.5}]},
         {"id":105,"availability":{"download_disabled":true},"beatmaps":[{"mode":"mania","cs":4}]}]
        """);
    var results = (await Search(osu, "A & B")).Items;
    Check(results.Length == 2 && results[1].KeyLabel == "6K", "all includes extra mania layouts only");
    var listing = results[0];
    Check(listing.SetId == 103 && !listing.Installed && listing.Summary.Contains("4K / 7K") &&
        mock.Last.Query.Contains("A%20%26%20B"), "mania search and encoding");
    Check((await Search(osu, "key=4 stars=4")).Items.Length == 0, "one difficulty must meet every filter");
    var filtered = (await Search(osu, "Local keys=7 stars>=4.1 stars<5")).Items.Single();
    Check(filtered.Difficulties is [{ Id: 766, Rating: 4.1, Keys: 7 }] && filtered.KeyLabel == "7K" &&
        Uri.UnescapeDataString(mock.Last.Query).Contains("q=Local cs=7 stars>4.09 stars<5"), "remote and local filtering");
    var six = (await Search(osu, "6K")).Items.Single();
    Check(six.SetId == 104 && Uri.UnescapeDataString(mock.Last.Query).Contains("cs=6"),
        "6K local and remote search");
    await BrowserChecks.Run(service, mock);
    await QueueChecks.Run(feed, listing);
    mock.Content = () => new StringContent("""
        {"data":{"sid":103,"title":"Local","bid_data":[{"mode":3,"CS":4,"bid":765,"star":2.4},{"mode":3,"CS":9,"bid":9999,"star":3.5}]}}
        """);
    var set = (await Search(osu, "https://osu.ppy.sh/beatmapsets/103#mania/765")).Items.Single();
    Check(set.SetId == 103 && set.BeatmapId == 765 && mock.Last.Query == "?K=103&T=0", "osu! set fragment");
    Check((await Search(osu, "old.ppy.sh/b/765")).Items.Single().File == set.File &&
        mock.Last.Query == "?K=765&T=1", "beatmap lookup");
    Check((await Search(osu, "103")).Items.Single().File == set.File, "bare set ID");
    Check((await Search(osu, "set=103 key=7")).Items.Length == 0 &&
        (await Search(osu, "key=4 id=765 stars=2")).Items.Single().BeatmapId == 765, "lookup filters");
    Check((await Search(osu, "id=9999 cs=9 stars=3")).Items.Single().KeyLabel == "9K", "9K by ID");
    await Reject(() => Search(osu, "id=999"), "no_mania");
    var progress = new List<TransferProgress>();
    mock.Redirect = new("https://cdn.sayobot.cn:25225/files/103");
    mock.Content = () => new ByteArrayContent(Package(false));
    var one = await service.InstallAsync(set, progress.Add, default);
    Check(!one.Existing && one.Title == "Local osu!" && store.Contains(listing) &&
        progress.Any(p => p.Received > 0 && p.Received == p.Total && p.Source == "Sayobot") &&
        progress.Last().Checking, "streamed OSZ and progress");
    int requests = mock.Calls;
    Check((await Install(listing)).Existing && mock.Calls == requests, "repeat without HTTP");
    await FilterChecks.Run(service, mock);
    await QueryRuleChecks.Run(service, mock);

    mock.Content = () => new StringContent("""
        [{"id":"no-zip","title":"Only page","downloads":[{"url":"https://example.org/archive.7z"}]},
         {"id":"bms_a","title":"Local BMS","downloads":[{"url":"https://drive.google.com/file/d/abc/view"},
            {"url":"https://www.dropbox.com/scl/fi/key/demo.zip?rlkey=keep&dl=0"}]},
         {"id":"bms_b","title":"Public folder","downloads":[{"url":"https://drive.google.com/file/d/def/view"}]}]
        """);
    var songs = (await Search(bms, "Local")).Items;
    Check(songs.Length == 3 && songs[0].File!.Query == "?rlkey=keep&dl=1" &&
        songs[1].File!.Query.Contains("id=def") && songs[2].File == null && songs[2].Page != null,
        "BMS direct ZIP, cloud share and page-only");
    await Reject(() => Install(songs[2]), "link");
    mock.Content = () => new StringContent("""
        [{"bms":{"id":"bms_a"},"laneType":"B_7K","playlevel":7,"difficulty":"HYPER","totalNotes":398,
          "bpm":{"min":189,"max":189},"packType":"INCLUDED","file":{"name":"map.bme","extension":".bme"}}]
        """);
    var detail = await service.ContentsAsync(songs[0], default);
    Check(mock.Last.AbsolutePath.EndsWith("/bms_a/patterns") && !detail.Filtered &&
        detail.Difficulties is [{ Name: "map.bme", Caption: "HYPER", Bpm: 189, Notes: 398 }], "BMS detail lookup");
    mock.Content = () => new ByteArrayContent(Package(true));
    var two = await Install(detail.SelectDifficulty(0));
    Check(two.Title == "Local BMS" && two.Identity != one.Identity, "BMS archive");
    var folder = DownloadedCharts.Folder(root.FullName);
    var state = LibrarySources.Read(root.FullName);
    Check(state.Active == folder && state.Focus == two.Identity, "download registered before opening song select");
    using (var library = await MountedSongs.OpenAsync(root.FullName, LibrarySources.Read(root.FullName), ""))
    {
        var snapshot = library.Read(library.Sources.Focus);
        Check(snapshot.Songs.Charts.Length == 2 && snapshot.Songs.Charts[snapshot.Focus].Metadata.Format == bms,
            "persisted source and focus");
        foreach (var chart in snapshot.Songs.Charts)
        {
            using var opened = PlayFiles.Open(chart, default, storyboard: false);
            Check(opened.Chart.Count > 0 && File.Exists(opened.AudioPath), "can open with music");
        }
    }

    requests = mock.Calls;
    foreach (string unsafeUrl in new[] { "file:///x.osz", "http://example.org/x.zip", "https://user@host.org/x.zip",
        "https://localhost/x.zip", "https://127.0.0.1/x.zip", "https://intranet/x.osz" })
        await Reject(() => Search(bms, unsafeUrl), "link");
    var direct = (await Search(osu, "https://example.org/test.osz?token=private")).Items.Single();
    var zip = (await Search(osu, "https://example.org/test.zip")).Items.Single();
    Check(zip.Format == bms && (await Search(bms, "https://example.org/test.osz")).Items.Single().Format == osu,
        "pasted package extension selects the provider");
    Check(mock.Calls == requests && direct.Title == "test.osz" && direct.Page == null, "direct URLs stay private");
    mock.Redirect = new("http://example.org/unsafe");
    await Reject(() => Install(direct), "link");
    mock.Content = () => new StringContent("<html>Login</html>", Encoding.UTF8, "text/html");
    await Reject(() => Install(zip), "webpage");
    mock.Content = () => new ByteArrayContent("not a zip"u8.ToArray());
    await Reject(() => Install(direct), "archive");
    mock.Content = () => new ByteArrayContent(Package(false, keys: 6));
    await Reject(() => Install(six), "no_mania");
    mock.Content = () => new ByteArrayContent(Package(false, keys: 6, setId: 104));
    var savedSix = await Install(six);
    Check(savedSix.Identity.Length > 0 && store.Contains(six) && (await Install(six)).Existing &&
        LibrarySources.Read(root.FullName).Focus == savedSix.Identity, "6K archive joins library and becomes selection");
    foreach (var (game, file, data) in new[]
    {
        (ChartFormat.Malody, "preview.mc", GameChecks.Malody),
        (ChartFormat.Quaver, "4K.qua", GameChecks.Quaver)
    })
    {
        var archive = (await Search(game, "https://example.org/missing-track.zip")).Items.Single();
        Check(archive.Format == game && !archive.ViaBrowser, $"ZIP keeps the selected {game} format");
        mock.Content = () => new ByteArrayContent(Package(false, sound: false, file: file, chart: data));
        await Reject(() => Install(archive), "missing_audio");
        Check(!store.Contains(archive), "chart without its main track never marks the package installed");
    }
    mock.Content = () => new ByteArrayContent(Package(true, sound: false));
    await Reject(() => Install(zip), "no_bms");
    mock.Content = () => new ByteArrayContent(Package(false));
    await Reject(() => Install(zip), "no_bms");
    mock.Content = () => new ByteArrayContent([]) { Headers = { ContentLength = (512L << 20) + 1 } };
    await Reject(() => Install(direct), "size");
    mock.Content = () => new ByteArrayContent(Package(false));
    using var cancel = new CancellationTokenSource();
    try
    {
        await service.InstallAsync(direct, _ => cancel.Cancel(), cancel.Token);
        throw new Exception("transfer did not cancel");
    }
    catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
    Check(!Directory.EnumerateFiles(Path.Combine(root.FullName, "incoming")).Any() &&
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Count() == 3, "failure/cancel cleanup");
    var separate = new ChartDownloads(feed, new DownloadedCharts(Path.Combine(root.FullName, "filtered")));
    mock.Content = () => new ByteArrayContent(Package(false, sound: false));
    var silent = await separate.InstallAsync(direct, _ => { }, default);
    Check(silent.Identity.Length > 0, "osu!mania packs can run on a virtual track");
    var mixed = (await Search(osu, "https://example.org/mixed.osz")).Items.Single();
    mock.Content = () => new ByteArrayContent(Package(false, multiple: true, firstMissing: true));
    var preferred = await separate.InstallAsync(mixed, _ => { }, default);
    mock.Content = () => new ByteArrayContent(Package(false, multiple: true));
    var seven = await separate.InstallAsync(filtered, _ => { }, default);
    var four = await separate.InstallAsync(listing.SelectDifficulty(0), _ => { }, default);
    Check(preferred.Identity == seven.Identity, "a silent difficulty displaced an available song");
    Check(seven.Identity != four.Identity && four.Existing &&
        (await separate.InstallAsync(listing.SelectDifficulty(1), _ => { }, default)).Identity == seven.Identity,
        "matched difficulty selected inside an installed multi-key pack");
    mock.Content = () => new StringContent("""
        [{"bms":{"id":"levels","title":"Sample"},"laneType":"B_7K","playlevel":7,"packType":"INCLUDED",
          "bpm":{"min":0.5,"max":15000150},
          "file":{"name":"map.bme","extension":".bme"}},
         {"bms":{"id":"levels"},"laneType":"B_7K","playlevel":9,"packType":"INCLUDED","file":{"extension":".bms"}},
         {"bms":{"id":"wrong"},"laneType":"B_5K","playlevel":7,"packType":"INCLUDED","file":{"extension":".bms"}},
         {"bms":{"id":"extra"},"laneType":"B_7K","playlevel":8,"packType":"ADDITIONAL","file":{"extension":".bms"}},
         {"bms":{"id":"high"},"laneType":"B_7K","playlevel":12,"packType":"INCLUDED","file":{"extension":".bms"}}]
        """);
    requests = mock.Calls;
    var sample = (await Search(bms, "Sample key=7 level=6-10")).Items.Single();
    Check(sample.PendingBmsId == "levels" && sample.Difficulties[0].VariableBpm &&
        sample.RatingLabel == "Lv. 7–9" && mock.Calls == requests + 1 &&
        mock.Last.Query.Contains("q=Sample&laneType=B_7K"), "BMS pattern grouping and deferred lookup");
    mock.Content = () => new StringContent("""{"id":"levels","downloads":[]}""");
    await Reject(() => Install(sample), "no_link");
    mock.Content = () => mock.Last.Host == "api.bmssearch.net"
        ? new StringContent("""{"id":"levels","downloads":[{"url":"https://example.org/sample.zip"}]}""")
        : new ByteArrayContent(Package(true));
    Check((await Install(sample.SelectDifficulty(0))).Title == two.Title, "filtered BMS resolves and opens");
    await Reject(() => Install(sample.SelectDifficulty(1)), "no_bms");
    await MirrorChecks.Run(root.FullName, listing, sample.SelectDifficulty(0), Package(false), Package(true));
    await DanDownloadChecks.Run(Path.Combine(root.FullName, "dan"), text => Package(false, chart: text));
    await BmsSourceChecks.Run(Path.Combine(root.FullName, "bms-sources"), Package(true));
    await BmsGradeChecks.Run(Path.Combine(root.FullName, "bms-dan"),
        (text, sound) => Package(true, sound: sound, chart: text));
    await GameChecks.Run(service, mock, folder, (file, text) => Package(false, file: file, chart: text));
    await StepManiaChecks.Run(service, mock, folder, (file, text) => Package(false, file: file, chart: text));
    await PmsChecks.Run(service, mock, folder, (file, text) => Package(false, file: file, chart: text));
    using (var library = await MountedSongs.OpenAsync(root.FullName, state, ""))
    {
        var charts = library.Read(state.Focus).Songs.Charts;
        Check(charts.Select(c => c.Metadata.Format).Distinct().Count() == 5, "all five format families in one library");
        foreach (var chart in charts)
        {
            using var opened = PlayFiles.Open(chart, default, storyboard: false);
            Check(opened.Chart.Count > 0 && File.Exists(opened.AudioPath), $"open {chart.FormatName}");
        }
    }
    await PackChecks.Run(Path.Combine(root.FullName, "packs"), Package(false, multiple: true), Package(false, setId: 104));
    await ImportQueueChecks.Run(Path.Combine(root.FullName, "import"), Package(false, multiple: true), Package(true),
        PackChecks.Pack(Package(false, setId: 105), Package(false, setId: 106)),
        (file, text) => Package(false, file: file, chart: text));
    await BrowserImportChecks.Run(Path.Combine(root.FullName, "browser"),
        (file, text) => Package(false, file: file, chart: text));
    await ImportStateChecks.Run(Path.Combine(root.FullName, "registration"), Package(false));
    Console.WriteLine("Downloads: seven catalogs, PMS lanes, StepMania packs, mirrors, remount, playback files and rejection checks passed.");
}
finally { root.Delete(true); }

sealed class Fixture : HttpMessageHandler
{
    public Func<HttpContent> Content = null!;
    public int Calls;
    public Uri Last = null!;
    public Uri? Redirect;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Calls++;
        Last = request.RequestUri!;
        if (Redirect is { } url)
        {
            Redirect = null;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = url } });
        }
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = Content() });
    }
}
