using System.IO.Compression;
using System.Text;
using YokkoNeko.Import.Tables;
using YokkoNeko.Library;
using YokkoNeko.Library.Tables;

internal static class TableChecks
{
    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new Exception("BMS table: " + reason);
    }

    public static async Task Run()
    {
        var folder = Directory.CreateTempSubdirectory("neko-table-");
        try
        {
            string path = Path.Combine(folder.FullName, "fixture.bms");
            await File.WriteAllTextAsync(path, "#TITLE Table\n#BPM 120\n#WAV01 sample.wav\n#00111:0101\n#00218:01\n");
            var index = new YokkoNeko.Library.Selection.SongIndex(await ChartScanner.ScanAsync(path));
            var chart = index.Charts.Single();
            var md5 = chart.Metadata.BmsMd5!.ToLowerInvariant();
            string header = """{"name":"BMS","symbol":"▼","level_order":["0-",2,1],"data_url":"data.json"}""";
            string data = $$"""
                [{"title":"A","level":1,"md5":"{{md5}}"},{"title":"B","level":"2","sha256":"{{chart.Sha256}}"},
                {"title":"Missing","level":"0-","md5":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},
                {"title":"Invalid","level":1,"md5":"no hash"}]
                """;
            var table = BmsTableReader.Read(Encoding.UTF8.GetBytes(data), "", default, Encoding.UTF8.GetBytes(header));
            var view = TableMatches.Match(table, index.Charts, default);
            Check(view.Total == 3 && view.Missing == 1 &&
                view.Levels.Select(l => l.Name).SequenceEqual(["▼0-", "▼2", "▼1"]) &&
                view.Levels[1].Songs[0].Index == 0 && view.Levels[2].Songs[0].Index == 0,
                "MD5, SHA-256, level order, missing count");
            var compressed = new MemoryStream();
            using (var gzip = new GZipStream(compressed, CompressionLevel.Fastest, true))
                gzip.Write(Encoding.UTF8.GetBytes($$"""{"folder":[{"name":"★11","song":[{"md5":"{{md5}}"}]}]}"""));
            Check(BmsTableReader.Read(compressed.ToArray(), "demo", default).Folders is [{ Name: "★11" }], "gzip .bmt");
            var store = new TableStore(folder.FullName, (_, _) => throw new InvalidOperationException("unexpected HTTP"));
            string meta = Path.Combine(folder.FullName, "header.json");
            await File.WriteAllTextAsync(meta, header);
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "data.json"), data);
            await store.Open(0, meta, false, index.Charts, default);
            await File.WriteAllTextAsync(meta, header.Replace("data.json", "../data.json"));
            try
            {
                await store.Open(0, meta, false, [], default);
                throw new Exception("accepted sibling escape");
            }
            catch (InvalidDataException) { }
            var cached = await store.Open(0, "", false, [], default);
            Check(cached.Total == 3 && cached.Missing == 3 && cached.Levels[0].Name == "▼0-",
                "offline cache after failed import and library change");
        }
        finally { folder.Delete(true); }
        Console.WriteLine("BMS metadata, table order, local import, installed counts and offline cache passed");
    }
}
