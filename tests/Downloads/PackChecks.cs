using System.IO.Compression;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

internal static class PackChecks
{
    internal static byte[] Pack(params byte[][] sets)
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
            for (int i = 0; i < sets.Length; i++)
            {
                using var set = zip.CreateEntry(i == 0 ? "Maps/first.osz" : "second.OSZ").Open();
                set.Write(sets[i]);
            }
        return bytes.ToArray();
    }

    public static async Task Run(string directory, byte[] first, byte[] second)
    {
        var mock = new Fixture();
        using var feed = new ChartFeed(mock);
        var service = new ChartDownloads(feed, new DownloadedCharts(directory));
        Task<ChartPage> Find(string term, int page = 0, bool packs = true) =>
            service.SearchAsync(ChartFormat.OsuMania, term, page, default, packs ? ChartListing.OsuPacks : ChartListing.Default);
        var entries = Enumerable.Range(342, 35).Reverse().Select(i => new
        {
            tag = $"SM{i}", name = $"osu!mania Beatmap Pack #{i}", pack_type = "standard",
            ruleset_id = i == 376 ? 0 : 3, beatmapset_count = 2, date = "2026-10-25T00:00:00Z",
            author = i == 374 ? "Archive" : "Test", url = $"https://packs.ppy.sh/SM{i}%20-%20Maps." + (i == 374 ? "7z" : "zip")
        });
        mock.Content = () => new StringContent(JsonSerializer.Serialize(new { beatmap_packs = entries }));
        var page = await Find("");
        var pack = page.Items.First();
        Check(page.Next == 32 && page.Items.Length == 32 && (await Find("", page.Next)).Items.Length == 2 &&
            pack is { IsOsuPack: true, HasOsuMirrors: false, PackTag: "SM375", SongCount: 2, Tracks.Length: 0 } &&
            pack.Sources is [{ Name: "osu!" }, { Name: "hinai" }] &&
            (await Find("archive")).Items.Single().Sources is [{ Name: "hinai" }] && mock.Calls == 1,
            "mania only, paging, cached keyword search and legacy ZIP source");
        Check(ChartQuery.Parse(ChartFormat.OsuMania, "key=4", ChartListing.OsuPacks).Problem == "osu_pack_filters" &&
            (await Find("https://example.org/pack.zip")).Items.Single().IsOsuPack &&
            (await Find("https://example.org/download?id=3")).Items.Single().IsOsuPack &&
            (await Find("https://packs.ppy.sh/SM375%20-%20Maps.zip", packs: false)).Items.Single().IsOsuPack &&
            mock.Calls == 1, "ZIP URLs are never sent to the index");
        mock.Content = () => new StringContent("""
            {"tag":"SM375","name":"osu!mania Beatmap Pack #375","pack_type":"standard","ruleset_id":3,
             "url":"https://packs.ppy.sh/SM375%20-%20Maps.zip","beatmapsets":[
              {"id":103,"title":"First","artist":"Test"},{"id":104,"title":"Second","title_unicode":"第二首","artist":"Test"}]}
            """);
        var detailed = await service.ContentsAsync(pack, default);
        var songs = detailed.Tracks;
        Check(songs is [{ Title: "First" }, { Title: "第二首" }] && mock.Last.AbsolutePath.EndsWith("/SM375"),
            "pack details on demand");
        foreach (string term in new[] { "375", "sm375", "pack=375", "https://osu.ppy.sh/beatmaps/packs/SM375" })
        {
            var item = (await Find(term, packs: term == "375")).Items.Single();
            int before = mock.Calls;
            Check(item.Page == pack.Page && item.SongCount == 2 && (await service.ContentsAsync(item, default)).Tracks.Length == 2 &&
                mock.Calls == before, "reuse full lookup " + term);
        }
        mock.Content = () => new StringContent("""
            {"data":{"sid":104,"title":"Second","bid_data":[{"mode":3,"CS":4,"bid":1040,"star":3.25}]}}
            """);
        var song = await service.TrackAsync(detailed, 1, default);
        Check(song is { SetId: 104, HasOsuMirrors: true, IsOsuPack: false } && song.Difficulties.Single().Id == 1040 &&
            detailed.Tracks.Length == 2 && !detailed.HasOsuMirrors, "pack song opens separately from its parent");
        mock.Content = () => mock.Last.Host == "api.sayobot.cn" ? new StringContent("<html>Busy</html>") :
            new StringContent("""
                {"id":104,"title":"Second","beatmaps":[{"id":1040,"mode":"mania","cs":4,"difficulty_rating":3.25}]}
                """);
        Check((await service.TrackAsync(detailed, 1, default)).Difficulties.Single().Id == 1040 &&
            mock.Last.AbsolutePath == "/v3/osu/beatmaps/s/104", "fall back to set metadata on service error");
        mock.Content = () => new ByteArrayContent(Pack(first));
        try { await service.InstallAsync(pack, _ => { }, default); throw new Exception("missing set accepted"); }
        catch (DownloadException e) when (e.Message == "pack_incomplete") { }
        Check(!Directory.Exists(DownloadedCharts.Folder(directory)), "no partial library entry");
        mock.Content = () => new ByteArrayContent(mock.Last.Host == "packs.ppy.sh" ? Pack(first) : Pack(first, second));
        int requests = mock.Calls;
        var saved = await service.InstallAsync(pack, _ => { }, default, "Mino");
        var folder = DownloadedCharts.Folder(directory);
        Check(requests + 2 == mock.Calls && saved.Title == pack.Title && !saved.Existing &&
            (await service.InstallAsync(pack, _ => { }, default)).Existing && requests + 2 == mock.Calls &&
            Directory.EnumerateFiles(folder, "*.zip", SearchOption.AllDirectories).Count() == 1 &&
            !(await Find("installed=no")).Items.Any(p => p.PackTag == pack.PackTag),
            "automatic pack fallback, repeat, installed filter and filename");
        var state = LibrarySources.Read(directory);
        Check(state.Active == folder && state.Focus == saved.Identity, "automatic pack registration");
        using var library = await MountedSongs.OpenAsync(directory, state, "");
        var view = library.Read(state.Focus);
        Check(view.Songs.Charts.Length == 3 && view.Songs.Groups.Length == 2 &&
            view.Songs.Packs.Any(p => p.Kind == PackKind.Archive && p.Songs.Length == 2) &&
            SongHistory.Identity(view.Songs.Charts[view.Focus]) == saved.Identity, "pack membership, keys and focus");
        foreach (var chart in view.Songs.Charts)
        {
            using var opened = PlayFiles.Open(chart, default, storyboard: false);
            Check(opened.Chart.Count > 0 && File.Exists(opened.AudioPath), "nested OSZ can open with audio");
        }
        await LocalTransferChecks.Run(directory, pack, Pack(first, second));
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
    }
}
