using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

internal static class DanDownloadChecks
{
    public static async Task Run(string root, Func<string, byte[]> package)
    {
        var set = DanPacks.Find(2609448)!;
        var item = OsuMirrors.Course(set);
        var mock = new Fixture();
        using var feed = new ChartFeed(mock);
        var downloads = new ChartDownloads(feed, new DownloadedCharts(root));
        var chart = """
            osu file format v14
            [General]
            AudioFilename: sound.wav
            Mode: 3
            [Metadata]
            Title:Translated
            Artist:Test
            Creator:Test
            Version:8th Dan
            BeatmapSetID:2609448
            BeatmapID:5900474
            [Difficulty]
            CircleSize:7
            [TimingPoints]
            0,500,4,2,1,50,1,0
            [HitObjects]
            64,192,100,1,0,0:0:0:0:
            64,192,2100,1,0,0:0:0:0:
            64,192,7200,1,0,0:0:0:0:
            64,192,9200,1,0,0:0:0:0:
            """;
        // A valid mania archive containing only the wrong difficulty must fail over.
        mock.Content = () => new ByteArrayContent(package(mock.Calls == 1 ? chart.Replace("5900474", "111") : chart));
        var saved = await downloads.InstallAsync(item, _ => { }, default);
        if (saved.Existing || mock.Calls != 2 || !mock.Last.AbsolutePath.EndsWith("/2609448"))
            throw new Exception("Dan mirror selection, validation and retry");
        using var mounted = await MountedSongs.OpenAsync(root, LibrarySources.Read(root), "");
        var directory = new DanDirectory(mounted.Read(saved.Identity).Songs.Charts, JudgeStyle.OsuStable);
        if (directory.Entries.Single().Rules.Family != DanFamily.Diadia ||
            directory.Packs.Missing("", 7, set.Series).Length != 2 ||
            directory.Search("2609448").Length != 1 ||
            !(await downloads.InstallAsync(item, _ => { }, default)).Existing || mock.Calls != 2)
            throw new Exception("Dan registration, discovery and local reuse");

        // A managed copy with only one of the two Stellium courses cannot fulfil the LN request.
        var shared = OsuMirrors.Course(DanPacks.Find(1061136)!);
        string regular = chart.Replace("2609448", "1061136").Replace("5900474", "2221603")
            .Replace("8th Dan", "Stellium Dan (Regular)");
        var folder = Directory.CreateDirectory(Path.Combine(DownloadedCharts.Folder(root), shared.PackageKey));
        var archive = Path.Combine(folder.FullName, "osu! 1061136 - Translated.osz");
        var original = package(regular);
        File.WriteAllBytes(archive, original);
        var partial = new DanDirectory(new SongIndex(await YokkoNeko.Library.ChartScanner.ScanAsync(archive)).Charts,
            JudgeStyle.OsuStable);
        if (partial.Packs.Missing("Stellium", 7, "Jinjin Regular").Length != 0 ||
            partial.Packs.Missing("Stellium", 7, "Jinjin LN").Single().SetId != shared.SetId)
            throw new Exception("Shared package is complete for one series only");
        using var combined = new MemoryStream();
        combined.Write(original);
        using (var zip = new System.IO.Compression.ZipArchive(combined, System.IO.Compression.ZipArchiveMode.Update, true))
        using (var writer = new StreamWriter(zip.CreateEntry("set/ln.osu").Open()))
            writer.Write(regular.Replace("2221603", "3170990").Replace("(Regular)", "(LN)"));
        mock.Content = () => new ByteArrayContent(mock.Calls == 3 ? original : combined.ToArray());
        if ((await downloads.InstallAsync(shared, _ => { }, default)).Existing || mock.Calls != 4 ||
            !(await downloads.InstallAsync(shared, _ => { }, default)).Existing || mock.Calls != 4 ||
            !File.ReadAllBytes(archive).SequenceEqual(original))
            throw new Exception("Preserve partial archives, reject incomplete transfers and reuse full OSZ");
    }
}
