using Realms;
using YokkoNeko.Library;

internal static class OsuCoverChecks
{
    public static async Task Run(DirectoryInfo root, string mania)
    {
        var local = root.CreateSubdirectory("local");
        string chart = Path.Combine(local.FullName, "chart.osu");
        string fallback = Path.Combine(local.FullName, "bg.jpg");
        File.WriteAllText(chart, mania.Replace("0,0,\"bg,1.jpg\",0,0", ""));
        File.WriteAllText(fallback, "fallback");
        if ((await ChartScanner.ScanAsync(chart)).Charts.Single().Background?.Path != fallback)
            throw new Exception("local cover without an event");
        File.WriteAllText(chart, mania);
        File.WriteAllText(Path.Combine(local.FullName, "bg,1.jpg"), "original");
        if (Path.GetFileName((await ChartScanner.ScanAsync(chart)).Charts.Single().Background?.Path) != "bg,1.jpg")
            throw new Exception("an inferred cover replaced the event image");

        string Store(char key)
        {
            string hash = new(key, 64);
            var folder = root.CreateSubdirectory(Path.Combine("files", hash[..1], hash[..2]));
            File.WriteAllText(Path.Combine(folder.FullName, hash), "fixture");
            return hash;
        }
        string path = Path.Combine(root.FullName, "client.realm");
        LazerFixture.CreateDatabase(path, Store('a'), Store('b'), Store('c'));
        string image = Store('f');
        if ((await ChartScanner.ScanAsync(path)).Charts.Single().Background != null)
            throw new Exception("storyboard sprite treated as a cover");

        async Task Check(string name, string source, string? expected)
        {
            using (var db = Realm.GetInstance(new RealmConfiguration(path) { IsDynamic = true }))
            {
                db.Write(() =>
                {
                    var set = db.DynamicApi.All("BeatmapSet").AsEnumerable().Single(s => !s.DynamicApi.Get<bool>("DeletePending"));
                    var files = set.DynamicApi.GetList<IEmbeddedObject>("Files");
                    while (files.Count > 2) files.RemoveAt(1);
                    files[1].DynamicApi.Set("Filename", name);
                    db.DynamicApi.All("Metadata").AsEnumerable().Single().DynamicApi.Set("Source", source);
                });
            }
            var result = await ChartScanner.ScanAsync(path);
            if (Path.GetFileName(result.Charts.Single().Background?.Path) != expected)
                throw new Exception($"Unexpected lazer fallback for {name} ({source})");
        }
        await Check("_stage.BMP", "", image);
        await Check("random.png", "", null);
        await Check("sb/random.png", "BMS", null);
        await Check("random.png", "BMS", image);
        using (var db = Realm.GetInstance(new RealmConfiguration(path) { IsDynamic = true }))
        {
            db.Write(() =>
            {
                var set = db.DynamicApi.All("BeatmapSet").AsEnumerable().Single(s => !s.DynamicApi.Get<bool>("DeletePending"));
                var files = set.DynamicApi.GetList<IEmbeddedObject>("Files");
                var extra = db.DynamicApi.AddEmbeddedObjectToList(files).DynamicApi;
                extra.Set("Filename", "another.jpg");
                extra.Set("File", RealmValue.Object(files[1].DynamicApi.Get<IRealmObject>("File")));
            });
        }
        if ((await ChartScanner.ScanAsync(path)).Charts.Single().Background != null)
            throw new Exception("ambiguous BMS images should not be guessed");
    }
}
