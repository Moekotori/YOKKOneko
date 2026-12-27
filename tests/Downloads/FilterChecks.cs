using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

internal static class FilterChecks
{
    public static async Task Run(ChartDownloads service, Fixture mock)
    {
        const ChartFormat osu = ChartFormat.OsuMania, bms = ChartFormat.Bms;
        if (!ChartQuery.Parse(bms, "ext=bmson").Matches(7, 10, extension: ".bmson"))
            throw new Exception("BMSON pattern filter");
        var query = ChartQuery.Parse(osu, "Blue 4k stars=3 status=loved bpm>149.99 bpm<=180 length<181 notes=800-1600 installed=no");
        if (query.Problem != "" || ChartQuery.Parse(osu, query.Compose()) != query || query.Text != "Blue" ||
            !query.Matches(4, 3.2, 150, 180, 800) || query.Matches(4, 3.2, 150, 181, 800) ||
            query.Matches(4, 3.2, 149.99, 160, 800) || query.Matches(4, 3.2, 165, 155, 0))
            throw new Exception("Numeric conditions must round trip and reject missing values.");
        foreach (var term in new[] { "status=maybe", "status=loved status=ranked", "bpm=180-120",
            "bpm=NaN", "length=1.5", "notes=-2", "notes>10 notes<=10", "installed=maybe", "ext=bme" })
            if (ChartQuery.Parse(osu, term).Problem.Length == 0) throw new Exception("Unexpected filter: " + term);
        foreach (var term in new[] { "ext=zip", "status=loved", "length=60" })
            if (ChartQuery.Parse(bms, term).Problem.Length == 0) throw new Exception("Unexpected BMS filter: " + term);

        mock.Content = () => new StringContent("""
            [{"id":103,"status":"loved","beatmaps":[{"mode":"mania","cs":4,"id":1001,"difficulty_rating":3.1,
               "bpm":160,"total_length":120,"count_circles":900}]},
             {"id":105,"status":"ranked","beatmaps":[{"mode":"mania","cs":4,"id":1002,"difficulty_rating":3.1,
               "bpm":160,"total_length":120,"count_circles":900}]},
             {"id":107,"status":"loved","bpm":167,"beatmaps":[
               {"mode":"mania","cs":4,"id":1003,"difficulty_rating":3.1,"total_length":181,"count_circles":900},
               {"mode":"mania","cs":4,"id":1004,"difficulty_rating":3.1,"total_length":175,"count_circles":790,"count_sliders":10},
               {"mode":"mania","cs":4,"id":1005,"difficulty_rating":3.1,"total_length":175,"count_circles":320}]}]
            """);
        var chart = (await service.SearchAsync(osu, query.Compose(), 0, default)).Items.Single();
        if (chart.SetId != 107 || chart.Status != "loved" || chart.Difficulties is not [{ Id: 1004, Notes: 800, Holds: 10, Bpm: 167 }] ||
            !mock.Last.Query.Contains("status=4") || mock.Last.Query.Contains("installed"))
            throw new Exception("Respect installed state, category, and every metric on a single chart.");
        mock.Content = () => new StringContent("""
            [{"bms":{"id":"mix"},"laneType":"B_14K","playlevel":10,"packType":"INCLUDED",
              "file":{"extension":".bme"},"bpm":{"min":98,"max":180},"totalNotes":1500},
             {"bms":{"id":"mix"},"laneType":"B_14K","playlevel":10,"packType":"INCLUDED",
              "file":{"extension":".bms"},"bpm":{"min":98,"max":165},"totalNotes":1600},
             {"bms":{"id":"mix"},"laneType":"B_14K","playlevel":10,"packType":"INCLUDED",
              "file":{"extension":".bme"},"bpm":{"min":98,"max":185},"totalNotes":1700}]
            """);
        var pack = (await service.SearchAsync(bms, "14K level=10 ext=.BME bpm=150-180 notes>=1500", 0, default)).Items.Single();
        if (pack.Difficulties is not [{ Keys: 14, Bpm: 180, VariableBpm: true, Notes: 1500 }] ||
            pack.ThumbnailKey != pack.Page || !mock.Last.Query.Contains("laneType=B_14K&fileExtension=.bme"))
            throw new Exception("BMS format, peak BPM, notes and preview identity.");
    }
}
