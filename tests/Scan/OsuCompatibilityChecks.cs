using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Realms;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class OsuCompatibilityChecks
{
    public static async Task Run(DirectoryInfo root, string mania)
    {
        OsuPlaceholderChecks.Run(root.CreateSubdirectory("placeholders").FullName);
        byte[] body = Encoding.UTF8.GetBytes(mania);
        string md5 = Convert.ToHexString(MD5.HashData(body));
        var lazer = await IncompleteRealm(root.CreateSubdirectory("lazer"), body, md5);
        await OsuCoverChecks.Run(root.CreateSubdirectory("covers"), mania);
        var stable = root.CreateSubdirectory("stable");
        var pack = stable.CreateSubdirectory("Songs/Training");
        // The archive sorts first. The last loose copy lacks its soundtrack.
        using (var archive = ZipFile.Open(Path.Combine(pack.FullName, "a.osz"), ZipArchiveMode.Create))
        {
            using (var music = archive.CreateEntry("music.ogg").Open()) music.Write("packed"u8);
            using (var chart = archive.CreateEntry("4.osu").Open()) chart.Write(body);
            using var extra = archive.CreateEntry("7.osu").Open();
            extra.Write(Encoding.UTF8.GetBytes(mania.Replace("CircleSize: 4", "CircleSize: 7")));
        }
        var local = pack.CreateSubdirectory("b");
        File.WriteAllBytes(Path.Combine(local.FullName, "4.osu"), body);
        File.WriteAllText(Path.Combine(local.FullName, "music.ogg"), "loose");
        File.WriteAllBytes(Path.Combine(pack.CreateSubdirectory("z").FullName, "4.osu"), body);
        using (var writer = new BinaryWriter(File.Create(Path.Combine(stable.FullName, "collection.db"))))
        {
            writer.Write(20261101);
            writer.Write(1);
            writer.Write((byte)11);
            writer.Write("Keys");
            writer.Write(1);
            writer.Write((byte)11);
            writer.Write(md5.ToLowerInvariant());
        }
        var scan = await ChartScanner.ScanAsync(stable.FullName);
        var original = scan.Collections.Single().Charts.Single();
        var single = new SongIndex(scan);
        if (original.Source != ChartSource.Local || original.Audio == null || single.Charts.Length != 2 ||
            !single.Packs.Any(p => p.Kind == PackKind.Collection && p.Four == 1))
            throw new Exception("unplayable duplicate hid a collection member");
        var joined = SongIndex.Combine([lazer, scan]);
        var four = joined.Charts.Single(c => c.Metadata.Keys == 4);
        if (joined.Groups.Length != 1 || joined.Charts.Length != 2 || four.File != original.File ||
            four.Audio != original.Audio || four.Metadata.Osu?.StarRating != 5.5 || original.Metadata.Osu?.StarRating != null ||
            joined.Packs.Count(p => p.Kind == PackKind.Collection && p.ChartCount == 1) != 2 ||
            joined.Packs.Single(p => p.Kind == PackKind.Folder) is not { Four: 1, Seven: 1, Songs.Length: 1 } ||
            joined.Packs.Single(p => p.Kind == PackKind.Archive).ChartCount != 2 ||
            joined.Packs.Single(p => p.Kind == PackKind.LazerSet).ChartCount != 1)
            throw new Exception("merged copies lost source membership, metadata or audio priority");
        using var opened = PlayFiles.Open(four, default);
        if (File.ReadAllText(opened.AudioPath) != "loose") throw new Exception("opened another copy's track");
        await MovieTrack(root.FullName, mania);
        await OsuVirtualTrackChecks.Run(root.CreateSubdirectory("no-music").FullName, mania);
    }

    private static async Task MovieTrack(string directory, string mania)
    {
        string path = Path.Combine(directory, "movie.osz");
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using (var movie = archive.CreateEntry("movie.MP4").Open()) movie.Write("fixture"u8);
            using (var map = archive.CreateEntry("track.osu").Open())
                map.Write(Encoding.UTF8.GetBytes(mania.Replace("music.ogg", "movie.mp4")));
            using var background = archive.CreateEntry("video.osu").Open();
            background.Write(Encoding.UTF8.GetBytes(mania.Replace("[Events]", "[Events]\nVideo,0,\"movie.MP4\"")));
        }
        var scan = await ChartScanner.ScanAsync(path);
        var chart = scan.Charts.Single(c => c.Audio != null);
        using var silent = PlayFiles.Open(scan.Charts.Single(c => c.Audio == null), default);
        if (PlayFiles.Supported(chart) != OperatingSystem.IsWindows() ||
            silent.VirtualDurationMs == 0 || silent.AudioPath != "")
            throw new Exception("only explicit Windows osu! MP4 audio should be a backing track");
        if (!OperatingSystem.IsWindows()) return;
        using var preview = new TrackFiles();
        using var play = PlayFiles.Open(chart, default);
        if (File.ReadAllText(preview.Open(chart, default)) != "fixture" || File.ReadAllText(play.AudioPath) != "fixture")
            throw new Exception("packed preview and play must use the explicit MP4");
    }

    private static async Task<ScanResult> IncompleteRealm(DirectoryInfo root, byte[] body, string md5)
    {
        string Store(string hash, byte[] data)
        {
            var folder = root.CreateSubdirectory(Path.Combine("files", hash[..1], hash[..2]));
            File.WriteAllBytes(Path.Combine(folder.FullName, hash), data);
            return hash;
        }
        string path = Path.Combine(root.FullName, "client.realm");
        string hash = Store(Convert.ToHexString(SHA256.HashData(body)), body);
        string audio = Store(new string('a', 64), "lazer"u8.ToArray());
        LazerFixture.CreateDatabase(path, hash, audio, new string('c', 64), md5);
        using (var db = Realm.GetInstance(new RealmConfiguration(path) { IsDynamic = true }))
        {
            db.Write(() =>
            {
                var map = db.DynamicApi.All("Beatmap").AsEnumerable().Single(m => !m.DynamicApi.Get<bool>("Hidden"));
                map.DynamicApi.Set("MD5Hash", "");
                var set = db.DynamicApi.All("BeatmapSet").AsEnumerable().Single(s => !s.DynamicApi.Get<bool>("DeletePending"));
                var files = set.DynamicApi.GetList<IEmbeddedObject>("Files");
                db.DynamicApi.AddEmbeddedObjectToList(files).DynamicApi.Set("Filename", "bg,1.jpg");
            });
        }
        var scan = await ChartScanner.ScanAsync(path);
        var chart = scan.Charts.Single();
        if (!scan.IsComplete || scan.Issues.Count != 0 || chart.OsuMd5 != md5 || chart.Metadata.Keys != 4 ||
            scan.Collections.Single().Charts.Single() != chart || chart.Background != null ||
            (await chart.ReadMetadataAsync()).Osu?.OnlineStatus != chart.Metadata.Osu?.OnlineStatus)
            throw new Exception("Realm recovery lost the file identity, collection or difficulty");
        using var opened = PlayFiles.Open(chart, default);
        if (File.ReadAllText(opened.AudioPath) != "lazer") throw new Exception("incomplete Realm file table");
        return scan;
    }
}
