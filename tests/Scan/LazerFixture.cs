using Realms;
using Realms.Schema;
using System.Security.Cryptography;
using System.Text;
using YokkoNeko.Library;

internal static class LazerFixture
{
    public static async Task Verify(string root)
    {
        var dbPath = Path.Combine(root, "client.realm");
        var data = Encoding.UTF8.GetBytes("""
            osu file format v14
            [General]
            AudioFilename: music.ogg
            Mode: 3
            [Difficulty]
            CircleSize: 7
            [TimingPoints]
            0,500,4,1,2,100,1,0
            [HitObjects]
            50,192,500,1,0,0:0:0:0:
            """);
        string chart = Convert.ToHexString(SHA256.HashData(data)), audio = new('b', 64), sample = new('c', 64);
        string Blob(string hash)
        {
            string folder = Directory.CreateDirectory(Path.Combine(root, "files", hash[..1], hash[..2])).FullName;
            string path = Path.Combine(folder, hash);
            File.WriteAllText(path, "unparsed blob");
            return path;
        }
        string chartPath = Blob(chart), audioPath = Blob(audio);
        File.WriteAllBytes(chartPath, data);
        File.WriteAllText(Blob(sample), "hit sound");
        CreateDatabase(dbPath, chart, audio, sample);
        var stamp = File.GetLastWriteTimeUtc(dbPath);
        foreach (string path in new[] { root, dbPath, Path.Combine(root, "files") })
        {
            using var mount = await LibraryMount.MountAsync(path);
            var result = mount.Snapshot;
            if (result.Issues.Count != 0) throw new Exception(result.Issues[0].Reason);
            var item = result.Charts.Single();
            if (result.Sets.Single().Difficulties.Single() != item ||
                result.Collections.Single().Charts.Single() != item || item.Metadata.Osu?.StarRating != 5.5)
                throw new Exception("lazer grouping");
            if (item.Source != ChartSource.Lazer || item.File.Path != chartPath || item.Audio?.Path != audioPath ||
                item.Metadata is not { Keys: 7, Title: "Song", NoteCount: 15, HoldCount: 3, CommonBpm: 155 } ||
                File.GetLastWriteTimeUtc(dbPath) != stamp) throw new Exception("lazer mount");
            using (var files = PlayFiles.Open(item, default))
                if (File.ReadAllText(files.SamplePaths.Single()) != "hit sound" ||
                    !files.SamplePaths.Single().EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("lazer sample bank");
            if (path == dbPath) continue;
            File.Move(dbPath, dbPath + ".offline");
            if ((await mount.RefreshAsync()).IsComplete || mount.Snapshot != result)
                throw new Exception("missing database replaced the index");
            File.Move(dbPath + ".offline", dbPath);
        }

        using var live = await LibraryMount.MountAsync(root);
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        live.Refreshed += update =>
        {
            if (update.IsComplete && update.Collections.FirstOrDefault()?.Name == "Renamed" &&
                update.Sets.Count == 0 && update.Collections[0].MissingMd5.Count == 1)
                changed.TrySetResult();
        };
        using (var db = Realm.GetInstance(new RealmConfiguration(dbPath) { IsDynamic = true }))
        {
            db.Write(() =>
            {
                db.DynamicApi.All("BeatmapCollection").AsEnumerable().Single().DynamicApi.Set("Name", "Renamed");
                foreach (var set in db.DynamicApi.All("BeatmapSet")) set.DynamicApi.Set("DeletePending", true);
            });
        }
        await changed.Task.WaitAsync(TimeSpan.FromSeconds(4));
    }

    private static void CreateDatabase(string path, string chart, string audio, string sample)
    {
        static Property Text(string key) => Property.Primitive(key, RealmValueType.String);
        static Property Int(string key) => Property.Primitive(key, RealmValueType.Int);
        static Property Float(string key) => Property.Primitive(key, RealmValueType.Float);
        var schema = new RealmSchema.Builder
        {
            new ObjectSchema.Builder("BeatmapSet")
            {
                Property.Primitive("ID", RealmValueType.Guid), Int("OnlineID"), Property.Primitive("DeletePending", RealmValueType.Bool),
                Property.ObjectList("Beatmaps", "Beatmap"), Property.ObjectList("Files", "Usage")
            },
            new ObjectSchema.Builder("Beatmap")
            {
                Text("Hash"), Text("MD5Hash"), Property.Primitive("StarRating", RealmValueType.Double),
                Property.Primitive("Hidden", RealmValueType.Bool), Int("OnlineID"),
                Property.Object("Ruleset", "Ruleset"), Property.Object("Difficulty", "Difficulty"),
                Property.Object("Metadata", "Metadata"), Text("DifficultyName"), Int("TotalObjectCount"),
                Int("EndTimeObjectCount"), Property.Primitive("BPM", RealmValueType.Double),
                Property.Primitive("Length", RealmValueType.Double)
            },
            new ObjectSchema.Builder("Metadata")
            {
                Text("Title"), Text("Artist"), Text("TitleUnicode"), Text("ArtistUnicode"), Text("Source"), Text("Tags"),
                Text("AudioFile"), Text("BackgroundFile"), Int("PreviewTime"), Property.Object("Author", "User")
            },
            new ObjectSchema.Builder("Ruleset") { Text("ShortName") },
            new ObjectSchema.Builder("BeatmapCollection")
                { Text("Name"), Property.PrimitiveList("BeatmapMD5Hashes", RealmValueType.String) },
            new ObjectSchema.Builder("File") { Text("Hash") },
            new ObjectSchema.Builder("Usage", ObjectSchema.ObjectType.EmbeddedObject)
                { Text("Filename"), Property.Object("File", "File") },
            new ObjectSchema.Builder("User", ObjectSchema.ObjectType.EmbeddedObject) { Text("Username") },
            new ObjectSchema.Builder("Difficulty", ObjectSchema.ObjectType.EmbeddedObject)
                { Float("CircleSize"), Float("OverallDifficulty"), Float("ApproachRate"), Float("DrainRate") }
        };
        using var db = Realm.GetInstance(new RealmConfiguration(path) { Schema = schema.Build(), IsDynamic = true });
        db.Write(() =>
        {
            var api = db.DynamicApi;
            var set = api.CreateObject("BeatmapSet").DynamicApi;
            set.Set("ID", Guid.NewGuid());
            var collection = api.CreateObject("BeatmapCollection").DynamicApi;
            collection.Set("Name", "Pack");
            collection.GetList<string>("BeatmapMD5Hashes").Add(new string('d', 32));
            api.CreateObject("BeatmapSet").DynamicApi.Set("DeletePending", true);
            var maps = set.GetList<IRealmObject>("Beatmaps");
            var hidden = api.CreateObject("Beatmap");
            hidden.DynamicApi.Set("Hidden", true);
            maps.Add((IRealmObject)hidden);
            var map = api.CreateObject("Beatmap");
            maps.Add((IRealmObject)map);
            map.DynamicApi.Set("Hash", chart);
            map.DynamicApi.Set("MD5Hash", new string('D', 32));
            map.DynamicApi.Set("StarRating", 5.5d);
            map.DynamicApi.Set("TotalObjectCount", 15);
            map.DynamicApi.Set("EndTimeObjectCount", 3);
            map.DynamicApi.Set("BPM", 155d);
            var rule = api.CreateObject("Ruleset");
            rule.DynamicApi.Set("ShortName", "mania");
            map.DynamicApi.Set("Ruleset", RealmValue.Object(rule));
            api.CreateEmbeddedObjectForProperty(map, "Difficulty").DynamicApi.Set("CircleSize", 7f);
            var meta = api.CreateObject("Metadata");
            map.DynamicApi.Set("Metadata", RealmValue.Object(meta));
            meta.DynamicApi.Set("Title", "Song");
            meta.DynamicApi.Set("AudioFile", "music.ogg");
            api.CreateEmbeddedObjectForProperty(meta, "Author").DynamicApi.Set("Username", "Creator");
            foreach (var (name, hash) in new[] { ("Music.ogg", audio), ("Normal-HitNormal2.ogg", sample) })
            {
                var usage = api.AddEmbeddedObjectToList(set.GetList<IEmbeddedObject>("Files"));
                usage.DynamicApi.Set("Filename", name);
                var file = api.CreateObject("File");
                file.DynamicApi.Set("Hash", hash);
                usage.DynamicApi.Set("File", RealmValue.Object(file));
            }
        });
    }
}

