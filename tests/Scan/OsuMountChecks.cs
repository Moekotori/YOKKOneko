using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Realms;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

// Exercise the actual Realm and stable readers against isolated, writable client
// fixtures. Only the fixture emulating osu! writes into either installation.
internal static class OsuMountChecks
{
    private static readonly string Audio = new('b', 64), Sample = new('c', 64);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("osu! mounts: " + message);
    }

    private static string Blob(string folder, string hash) =>
        Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "files", hash[..1], hash[..2])).FullName, hash);

    private static string[] Inventory(string root) => Directory.EnumerateFileSystemEntries(root, "*",
        SearchOption.AllDirectories).Order().Select(path => Directory.Exists(path) ? path :
            path + "|" + File.GetLastWriteTimeUtc(path).Ticks + "|" +
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))).ToArray();

    public static async Task Run(DirectoryInfo root, string mania)
    {
        string profile = root.CreateSubdirectory("profile").FullName;
        string stable = root.CreateSubdirectory("stable").FullName;
        string songs = Directory.CreateDirectory(Path.Combine(stable, "Songs")).FullName;
        string lazer = root.CreateSubdirectory("lazer").FullName;
        string redirect = root.CreateSubdirectory("portable").FullName;
        File.WriteAllText(Path.Combine(redirect, "storage.ini"), "FullPath = " + lazer);
        string realm = Path.Combine(lazer, "client.realm");
        string database = Path.Combine(stable, "collection.db");
        string seven = mania.Replace("CircleSize: 4", "CircleSize: 7").Replace("Title: Sample", "Title: Song");
        byte[] bytes = Encoding.UTF8.GetBytes(seven);
        byte[] incoming = Encoding.UTF8.GetBytes(seven.Replace("Title: Song", "Title: New lazer"));
        string incomingMd5 = Convert.ToHexString(MD5.HashData(incoming));
        string sha = Convert.ToHexString(SHA256.HashData(bytes)), md5 = Convert.ToHexString(MD5.HashData(bytes));
        string folder = Directory.CreateDirectory(Path.Combine(songs, "Original")).FullName;
        File.WriteAllBytes(Path.Combine(folder, "song.osu"), bytes);
        File.WriteAllText(Path.Combine(folder, "music.ogg"), "");
        File.WriteAllBytes(Blob(lazer, sha), bytes);
        File.WriteAllText(Blob(lazer, Audio), "audio");
        using (var writer = new BinaryWriter(File.Create(database)))
        {
            writer.Write(20261101);
            writer.Write(1);
            writer.Write((byte)11);
            writer.Write("Training");
            writer.Write(2);
            writer.Write((byte)11);
            writer.Write(incomingMd5);
            writer.Write((byte)11);
            writer.Write(md5);
        }
        // A direct read must also work without pre-existing .lock or .management files.
        string writerDb = Path.Combine(root.CreateSubdirectory("author").FullName, "client.realm");
        LazerFixture.CreateDatabase(writerDb, sha, Audio, Sample, md5, 45, "Unit");
        File.Copy(writerDb, realm);
        var stableBefore = Inventory(stable);
        var lazerBefore = Inventory(lazer);
        var sources = LibrarySources.Read(profile).MountOsu([stable, redirect, songs, database, realm, lazer,
            Path.Combine(lazer, "files"), Path.Combine(redirect, "storage.ini")]);
        Check(sources.Roots.SequenceEqual([stable, redirect]) && sources.Active == LibrarySources.All,
            "alias was mounted twice");
        var locations = OsuLibraryLocations.Find(sources.Roots).Where(x => x.SourceIndex >= 0).ToArray();
        Check(locations is [{ Client: OsuClient.Stable }, { Client: OsuClient.Lazer }],
            "installations not recognized");
        SongIndex lazerOnly;
        using (var single = await LibraryMount.MountAsync(realm, autoSync: false))
        {
            Check(single.Snapshot.Charts.Count == 1, single.Snapshot.Issues.FirstOrDefault()?.Reason ?? "Realm reader");
            _ = PlayFiles.ReadNotes(single.Snapshot.Charts[0], default);
            lazerOnly = new SongIndex(single.Snapshot);
            await CheckSets(root.CreateSubdirectory("complement"), single.Snapshot,
                mania.Replace("Title: Sample", "Title: Song"));
        }
        Check(Inventory(lazer).SequenceEqual(lazerBefore), "read-only Realm wrote client files");
        using (var monitor = await LibraryMount.MountAsync(realm))
        {
            var charts = monitor.Snapshot.Charts;
            var refreshed = new TaskCompletionSource<ScanResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            monitor.Refreshed += update => refreshed.TrySetResult(update);
            string unrelated = Blob(lazer, "bb" + new string('a', 62));
            File.WriteAllText(unrelated, "unrelated client file");
            var update = await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Check(update.Progress.Reused == 1 && ReferenceEquals(charts, update.Charts),
                "unrelated file forced a chart refresh");
            File.Delete(unrelated);
        }
        using var library = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse);
        var view = library.Read(null);
        string focus = SongHistory.Identity(view.Songs.Charts.First());
        await library.Validation.WaitAsync(TimeSpan.FromSeconds(3));
        if (library.Changed) view = library.Read(focus);
        Check(!library.ShowingBatch && library.Watching(stable) && library.Watching(redirect) &&
            view.Songs.Charts.Length == 1 && view.Songs.Groups.Length == 1,
            $"expected one playable copy, got {view.Songs.Charts.Length}, {view.Warning}");
        Check(view.Songs.Packs.Count(p => p.Kind == PackKind.Collection && p.Seven == 1) == 2 &&
            view.Songs.Packs.Any(p => p.Kind == PackKind.Folder) &&
            view.Songs.Packs.Any(p => p.Kind == PackKind.LazerSet), "deduplication dropped pack membership");
        Check(Inventory(stable).SequenceEqual(stableBefore) && Inventory(lazer).SequenceEqual(lazerBefore),
            "mount wrote client files");
        await CheckHistory(profile, lazerOnly, view.Songs);

        async Task WaitForSong(string title, int count)
        {
            var timer = Stopwatch.StartNew();
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            while (!view.Songs.Charts.Any(c => c.Metadata.Title == title))
            {
                if (library.PrepareUpdate()) view = library.Read(focus);
                else await Task.Delay(8, limit.Token);
            }
            Check(view.Songs.Charts.Length == count && view.Focus >= 0 &&
                SongHistory.Identity(view.Songs.Charts[view.Focus]) == focus, "new song or focus mismatch");
            Console.WriteLine($"{title} visible in {timer.Elapsed.TotalMilliseconds:F0} ms, focus retained");
        }

        string added = Directory.CreateDirectory(Path.Combine(songs, "More")).FullName;
        File.WriteAllText(Path.Combine(added, "music.ogg"), "");
        File.WriteAllText(Path.Combine(added, "new.osu"), mania.Replace("Title: Sample", "Title: New stable"));
        await WaitForSong("New stable", 2);

        string newSha = Convert.ToHexString(SHA256.HashData(incoming));
        File.WriteAllBytes(Blob(lazer, newSha), incoming);
        using (var db = Realm.GetInstance(new RealmConfiguration(realm) { IsDynamic = true }))
            db.Write(() => LazerFixture.AddSet(db, newSha, incomingMd5, "New lazer", Audio, Sample));
        await WaitForSong("New lazer", 3);
        CheckTraining(view.Songs);
        library.Dispose();
        using var restart = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse);
        var restored = restart.Read(focus);
        Check(restored.Songs.Charts.Length == 3 && restored.Focus >= 0 && restored.Reused == 4, "combined restart");
        CheckTraining(restored.Songs);
        await restart.Validation.WaitAsync(TimeSpan.FromSeconds(3));
        Check(!restart.Changed, "unchanged combined restart requested an update");
        Check(restored.Songs.Charts[restored.Focus].Source == ChartSource.Local, "expected unpacked stable file");
        // Simulate the client removing an asset. The second client still has a playable copy.
        File.Move(Path.Combine(folder, "music.ogg"), Path.Combine(root.FullName, "paused.ogg"));
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        while (!restart.PrepareUpdate()) await Task.Delay(8, limit.Token);
        var fallback = restart.Read(focus);
        Check(fallback.Focus >= 0 && fallback.Songs.Charts.Length == 3 &&
            fallback.Songs.Charts[fallback.Focus].Source == ChartSource.Lazer, "available copy did not take over");
        CheckTraining(fallback.Songs);
        restart.Dispose();
        var beforeRemove = Inventory(stable);
        var remaining = (sources with { Focus = focus }).Remove(0);
        remaining.Save(profile);
        using var standalone = await MountedSongs.OpenAsync(profile, LibrarySources.Read(profile), "");
        var solo = standalone.Read(standalone.Sources.Focus);
        Check(solo.Focus >= 0 && solo.Songs.Charts.Length == 2 &&
            SongHistory.Identity(solo.Songs.Charts[solo.Focus]) == focus && Inventory(stable).SequenceEqual(beforeRemove),
            "removing the stable link lost focus or changed the source");
        standalone.Dispose();
        await CheckReconnect(profile, remaining, redirect, lazer);
        Console.WriteLine("PASS: read-only osu!stable + lazer mounts, aliases, shared catalog and live additions");
    }

    private static async Task CheckReconnect(string profile, LibrarySources state, string redirect, string target)
    {
        string config = Path.Combine(redirect, "storage.ini");
        File.WriteAllText(config, "FullPath = " + target + "-unavailable");
        using var live = await MountedSongs.OpenAsync(profile, state, "", mode: LibraryOpenMode.Browse);
        var cached = live.Read(state.Focus);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        await live.Validation.WaitAsync(limit.Token);
        var offline = live.Read(state.Focus);
        Check(cached.Songs.Charts.Length == 2 && offline.Songs.Charts.Length == 2 &&
            offline.Warning != null && !live.Watching(redirect), "offline library lost its last complete index");
        File.WriteAllText(config, "FullPath = " + target);
        while (!live.PrepareUpdate()) await Task.Delay(8, limit.Token);
        var reconnected = live.Read(state.Focus);
        Check(live.Watching(redirect) && reconnected.Warning == null && reconnected.Focus >= 0 &&
            reconnected.Songs.Charts.Length == 2, "storage.ini target did not recover after an offline start");
    }

    private static void CheckTraining(SongIndex index)
    {
        var training = index.Packs.Single(p => p.Kind == PackKind.Collection && p.Name == "Training");
        Check(training.Songs.SelectMany(s => s.Charts).Select(id => index.Charts[id].Metadata.Title)
            .SequenceEqual(["New lazer", "Song"]), "stable collection missing a lazer difficulty or out of order");
    }

    private static async Task CheckSets(DirectoryInfo stable, ScanResult lazer, string chart)
    {
        File.WriteAllText(Path.Combine(stable.FullName, "music.ogg"), "");
        async Task<SongIndex> Combine(string content)
        {
            File.WriteAllText(Path.Combine(stable.FullName, "other.osu"), content);
            return SongIndex.Combine([lazer, await ChartScanner.ScanAsync(stable.FullName)]);
        }

        var index = await Combine(chart);
        Check(index.Groups.Length == 1 && index.Four == 1 && index.Seven == 1 &&
            index.Packs.Single(p => p.Kind == PackKind.LazerSet) is { Four: 0, Seven: 1 } &&
            index.Packs.Single(p => p.Kind == PackKind.Folder) is { Four: 1, Seven: 0 },
            "disjoint keys in a shared set or incorrect source membership");
        Check((await Combine(chart.Replace("CircleSize: 4", "CircleSize: 7") + "\n// edit")).Charts.Length == 2,
            "edited difficulty was dropped");
        Check((await Combine(chart.Replace("BeatmapSetID: 45", "BeatmapSetID: 46"))).Groups.Length == 2,
            "unrelated sets with the same title were joined");
    }

    private static async Task CheckHistory(string profile, SongIndex lazer, SongIndex merged)
    {
        var history = new SongHistory(profile);
        Check(lazer.Groups[0].Key != merged.Groups[0].Key && history.Toggle(lazer, 0), "lazer favourite");
        history.Played(merged, 0);
        await history.FlushAsync();
        history = new SongHistory(profile);
        foreach (var index in new[] { lazer, merged })
        {
            Check(history.Liked(index, 0) &&
                index.Query("", 7, SongShelf.Favourites, SongOrder.Title, history).Length == 1 &&
                index.Query("", 0, SongShelf.Recent, SongOrder.Title, history).Length == 1,
                "shelves did not follow the song after switching clients");
        }
        Check(!history.Toggle(merged, 0) && !history.Liked(lazer, 0), "unlike from combined catalog");
        await history.FlushAsync();
    }
}
