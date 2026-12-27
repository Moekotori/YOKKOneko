using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

// All responses come from Fixture. Packages contain only local charts and silent WAV data.
internal static class GameChecks
{
    internal const string Quaver = """
        Mode: Keys4
        Title: Local Quaver
        Artist: Test
        Creator: Tester
        MapId: 404
        MapSetId: 103
        DifficultyName: Normal
        AudioFile: sound.wav
        TimingPoints: [{Bpm: 120}]
        HitObjects:
        - {Lane: 1, StartTime: 100}
        """;
    internal const string Simfile = """
        #TITLE:Local Etterna;#ARTIST:Test;#MUSIC:sound.wav;#BPMS:0=120;
        #NOTES:dance-single:Test:Easy:5:0,0,0,0,0:
        1000
        0000
        0010
        0000;
        """;
    internal const string Malody = """
        {"meta":{"mode":0,"mode_ext":{"column":4},"song":{"title":"Local Malody","artist":"Test"}},
         "time":[{"beat":[0,0,1],"bpm":120}],
         "note":[{"beat":[0,0,1],"type":1,"sound":"sound.wav"},{"beat":[1,0,1],"column":0}]}
        """;
    internal const string Set = """
        {"id":103,"title":"Local Quaver","artist":"Test","creator_username":"Tester","maps":[
         {"id":404,"mapset_id":103,"game_mode":1,"ranked_status":2,"difficulty_rating":15.253,
          "bpm":160,"length":182500,"count_hitobject_normal":810,"count_hitobject_long":50,"difficulty_name":"Normal"},
         {"id":405,"mapset_id":103,"game_mode":2,"ranked_status":2,"difficulty_rating":22,"difficulty_name":"Hard"},
         {"id":406,"mapset_id":103,"game_mode":1,"ranked_status":1,"difficulty_rating":11,"difficulty_name":"Extra"}]}
        """;
    private const string Pack = """
        {"id":45,"name":"Local pack","overall":"18.32","song_count":42,"size":"85.25 MB",
         "download":"https://example.org/pack.zip","mirror":"https://example.net/alternate.zip",
         "banner_path":"https://storage.etternaonline.com/banner.webp"}
        """;

    public static async Task Run(ChartDownloads service, Fixture mock, string folder, Func<string, string, byte[]> package)
    {
        const ChartFormat osu = ChartFormat.OsuMania, quaver = ChartFormat.Quaver, etterna = ChartFormat.Etterna;
        Task<ChartPage> Find(ChartFormat source, string query) => service.SearchAsync(source, query, 0, default);
        Task<SavedChart> Install(ChartOffer item) => service.InstallAsync(item, _ => { }, default, "Mino");

        var dr = ChartQuery.Parse(quaver, "Local 4K dr=12-20 length>=180 notes>=850 bpm<=180");
        Check(dr.Problem == "" && dr.ListingStatus == "ranked" && dr.RatingField == "rating" &&
            ChartQuery.Parse(quaver, dr.Compose()) == dr, "Quaver search round trip");
        Check(ChartQuery.Parse(quaver, "status=loved").Problem == "quaver_status" &&
            ChartQuery.Parse(quaver, "stars=5").Problem == "quaver_rating" &&
            ChartQuery.Parse(etterna, "key=4").Problem == "pack_filters", "separate search grammars");
        mock.Content = () => new StringContent("""{"total":34,"mapsets":[""" + Set + "]}");
        var result = await Find(quaver, dr.Compose());
        var item = result.Items.Single();
        Check(result.Next == 1 && !item.HasOsuMirrors && !item.Installed &&
            item.Difficulties.Single() is { Id: 404, Notes: 860, Holds: 50 } &&
            item.RatingLabel == "DR 15.25" && mock.Last.Query.Contains("mode=1") &&
            mock.Last.Query.Contains("search=Local") && item.Thumbnail?.Host == "cdn.quavergame.com",
            "Quaver matches one difficulty and distinguishes equal osu! set IDs");
        Check((await Find(quaver, "mapper=Tester diff=normal ln>=5 length=3:02")).Items.Single()
            .Difficulties is [{ Id: 404 }], "Quaver difficulty name, hold ratio and duration");
        var extra = (await Find(quaver, "status=unranked")).Items.Single();
        Check(extra.Status == "unranked" && extra.Difficulties.Single() is { Id: 406, Holds: null } && mock.Last.Query.Contains("ranked_status=1"),
            "unranked Quaver search with missing LN data");
        mock.Content = () => mock.Last.AbsolutePath.EndsWith("/map/404")
            ? new StringContent("""{"map":{"id":404,"mapset_id":103}}""")
            : new StringContent("{\"mapset\":" + Set + "}");
        var mapLink = (await Find(osu, "https://quavergame.com/mapsets/103/maps/404")).Items.Single();
        Check(mapLink.Format == quaver && mapLink.BeatmapId == 404 && (await Find(quaver, "id=404")).Items.Single().SetId == 103,
            "Quaver map and set lookup");
        mock.Content = () => new ByteArrayContent(package("test.qua", Quaver));
        var saved = await Install(item.SelectDifficulty(0));
        Check(saved.Title == "Local Quaver" && mock.Last.Host == "quavergame.com" &&
            (await Install(mapLink)).Existing && Directory.Exists(Path.Combine(folder, "quaver-103")) &&
            Directory.Exists(Path.Combine(folder, "osu-103")), "Quaver package installation and reuse");
        try { await Install(extra); throw new Exception("wrong Quaver map accepted"); }
        catch (DownloadException e) when (e.Message == "no_keys") { }

        string large = Pack.Replace("85.25 MB", "1.5 GB").Replace("\"id\":45", "\"id\":46");
        mock.Content = () => new StringContent("{\"meta\":{\"last_page\":2},\"data\":[" + Pack + "," + large + "]}");
        var packs = await Find(etterna, "Local msd=12-20");
        var pack = packs.Items.First();
        Check(packs.Next == 1 && pack.SongCount == 42 && pack.Sources.Length == 2 &&
            pack.Detail.Contains("MSD 18.32") && packs.Items.Last() is { Oversized: true, CanDownload: false, Page: not null },
            "Etterna pack metadata, alternate source and size limit");
        Check((await Find(etterna, "msd>=19")).Items.Length == 0, "Etterna pack rating filter");
        Check((await Find(etterna, "title=Local songs=42 msd>=18")).Items.Length == 2 &&
            (await Find(etterna, "曲目数>42")).Items.Length == 0, "Etterna title and song count");
        mock.Content = () => new StringContent("{\"data\":" + Pack + "}");
        Check((await Find(osu, "https://etternaonline.com/packs/45")).Items.Single().Format == etterna, "Etterna pack lookup");
        mock.Content = () => mock.Last.Host == "example.org" ? new ByteArrayContent(package("test.qua", Quaver))
            : new ByteArrayContent(package("test.sm", Simfile));
        Check((await Install(pack)).Title == pack.Title && mock.Last.Host == "example.net", "simfile pack title and mirror fallback");

        int before = mock.Calls;
        var direct = (await Find(osu, "https://example.org/set.mcz?token=local")).Items.Single();
        Check(direct.Format == ChartFormat.Malody && (await Find(osu, "https://example.org/set.qp")).Items.Single().Format == quaver &&
            (await Find(osu, "https://example.org/set.smzip")).Items.Single().Format == etterna &&
            (await Find(etterna, "https://example.org/set.zip")).Items.Single().Format == etterna &&
            before == mock.Calls, "direct links are identified locally");
        mock.Content = () => new ByteArrayContent(package("test.mc", Malody));
        Check((await Install(direct)).Title == "Local Malody" && (await Install(direct)).Existing,
            "Malody package installation and reuse");
        try { await Find(ChartFormat.Malody, "keyword"); throw new Exception("Malody keyword accepted"); }
        catch (DownloadException e) when (e.Message == "malody_link") { }
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
    }
}
