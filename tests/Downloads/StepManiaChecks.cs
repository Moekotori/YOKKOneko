using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Downloads;

internal static class StepManiaChecks
{
    internal const string Simfile = """
        #TITLE:Step;#MUSIC:sound.wav;#BPMS:0=120;
        #NOTES:dance-single:Test:Easy:1:0,0,0,0,0:
        1000
        0010;
        """;

    public static async Task Run(ChartDownloads service, Fixture mock, string folder, Func<string, string, byte[]> package)
    {
        const ChartListing step = ChartListing.StepMania;
        const ChartFormat format = ChartFormat.Etterna;
        Task<ChartPage> Find(string text, int offset = 0) => service.SearchAsync(format, text, offset, default, step);
        var query = ChartQuery.Parse(format, "4K Jam type=itg installed=no", step);
        Check(query is { Text: "4K Jam", Problem: "", PackType: "itg", HideInstalled: true } &&
            ChartQuery.Parse(format, query.Compose(), step) == query &&
            ChartQuery.Parse(format, "msd=15", step).Problem == "step_filters" &&
            ChartQuery.Parse(format, "type=ddr type=pad", step).Problem == "step_filters", "separate filters");
        var direct = (await Find("https://example.org/sample.zip")).Items.Single();
        Check(direct is { Format: format, Game: "StepMania", Page: null }, "direct ZIP stays in StepMania");

        var index = """"
            ID, Pack Name, Song Count, Size, Sync, PackType, Substyle, Min Version
            200, "4K Jam, ""Stage""", 20, 10485760, n/a, itg, technical, Stepmania 3.9
            199, "Large", 10, 6500000000, n/a, ddr, None, Stepmania 3.9
            198, "Missing", 0, 10000, n/a, itg, None, Stepmania 3.9
            200, "Duplicate", 20, 10485760, n/a, itg, None, Stepmania 3.9
            197, "Corrupt", 1, -42, n/a, itg, None, Stepmania 3.9
            """" + "\n" + string.Join('\n', Enumerable.Range(1, 33).Select(i =>
                $"{i}, \"Keyboard {i}\", 1, 4096, n/a, keyboard, None, Stepmania 5"));
        int before = mock.Calls;
        mock.Content = () => new StringContent(index);
        var results = await Find("");
        var pack = results.Items.First();
        Check(mock.Last.AbsolutePath == "/api/packs" && results.Next == 32 && results.Items.Length == 32 &&
            (await Find("", 32)) is { Next: -1, Items.Length: 3 } &&
            (await Find("type=keyboard", 32)).Items.Single().Title == "Keyboard 1", "cached paging");
        Check((await Find("title=stage songs>=20 -large type=itg")).Items.Single().Page == pack.Page,
            "StepMania title and song count before paging");
        Check(pack.Title == "4K Jam, \"Stage\"" && pack.Detail.Contains("10 MiB") &&
            pack is { Game: "StepMania", SongCount: 20, PackType: "itg", Sources.Length: 2, HasOsuMirrors: false } &&
            (await Find("stage 4k type=itg")).Items.Single().Page == pack.Page &&
            (await Find("type=ddr")).Items.Single() is { Oversized: true, CanDownload: false, Page: not null },
            "quoted name, pack types and 64-bit sizes");
        foreach (string term in new[] { "200", "pack=200", "stepmaniaonline.net/pack/200", "https://stepmaniaonline.net/download/mirror/200/" })
            Check((await Find(term)).Items.Single().PackageKey == pack.PackageKey, "stable pack ID " + term);
        Check((await service.SearchAsync(ChartFormat.OsuMania, "https://stepmaniaonline.net/download/pack/200/", 0, default))
            .Items.Single().Game == "StepMania" && mock.Calls == before + 1, "link detection reuses one index");
        mock.Content = () => new StringContent("""
            {"data":[
              ["<img data-src=\"/media/images/packs/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.png\">","<a href=\"/pack/200\">Name</a>"],
              ["<img src=\"https://example.org/fake.png\">","<a href=\"/pack/199\">Other</a>"],
              ["<img src=\"/media/images/packs/../../fake.png\">","<a href=\"/pack/8\">Other</a>"]]}
            """);
        var covers = await service.CoversAsync(results.CoverIndex!, default);
        Check(covers.Count == 1 && covers[pack.Page!].Host == "stepmaniaonline.net", "restricted banner paths by ID");
        mock.Content = () => mock.Last.AbsolutePath.Contains("mirror") ? new ByteArrayContent(package("test.sm", Simfile))
            : new StringContent("unavailable");
        var saved = await service.InstallAsync(pack, _ => { }, default);
        Check(!saved.Existing && saved.Title == pack.Title && mock.Last.AbsolutePath == "/download/mirror/200/" &&
            (await service.InstallAsync(pack, _ => { }, default)).Existing &&
            (await Find("type=itg installed=no")).Items.Length == 0, "mirror, title, recheck and hiding");
        var local = (await ChartScanner.ScanAsync(Path.Combine(folder, pack.PackageKey))).Charts.Single();
        using var opened = PlayFiles.Open(local, default);
        Check(opened.Chart.Keys == 4 && SongHistory.Identity(local) == saved.Identity, "4K pack opens");
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("StepMania: " + name);
    }
}
