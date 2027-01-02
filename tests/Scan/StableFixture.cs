using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class StableFixture
{
    private static async Task CheckThumbnails(DirectoryInfo root, string mania, IndexedChart summary)
    {
        string path = Path.Combine(root.FullName, "intro.osu");
        File.WriteAllText(path, mania.Replace("0,0,\"bg,1.jpg\",0,0", ""));
        var intro = summary with
        {
            File = new(path), OsuMd5 = Convert.ToHexString(MD5.HashData(File.ReadAllBytes(path)))
        };
        var songs = new SongIndex([new BeatmapSet("course", [intro, summary]), new BeatmapSet("empty", [intro])]);
        var selected = await intro.ReadDetailsAsync();
        var expected = (await summary.ReadDetailsAsync()).Background;
        if (selected.Background != null || expected == null || songs.CoverOf(0) != null ||
            await songs.ResolveThumbnailAsync(0, default) != expected ||
            await songs.ResolveThumbnailAsync(0, default, selected) != expected ||
            await songs.ResolveThumbnailAsync(2, default) != null)
            throw new Exception("stable thumbnail fallback must stay within the same set");
        string local = Path.Combine(root.FullName, "bg.jpg");
        File.WriteAllText(local, "fallback");
        if ((await songs.ResolveThumbnailAsync(2, default))?.Path != local)
            throw new Exception("stable summary missed a local cover without a background event");
    }

    public static async Task Verify(DirectoryInfo root, string mania)
    {
        var set = root.CreateSubdirectory("maps/pack");
        string chart = Path.Combine(set.FullName, "test.osu");
        string db = Path.Combine(root.FullName, "osu!.db");
        File.WriteAllText(Path.Combine(root.FullName, $"osu!.{Environment.UserName}.cfg"), "BeatmapDirectory = \"maps/\"");
        File.WriteAllText(Path.Combine(root.FullName, "osu!.another-user.cfg"), "BeatmapDirectory = absent");
        File.WriteAllText(chart, mania);
        File.WriteAllText(Path.Combine(set.FullName, "music.ogg"), "");
        File.WriteAllText(Path.Combine(set.FullName, "bg,1.jpg"), "");
        File.WriteAllText(Path.Combine(set.FullName, "Unit - Sample (Alice).osb"),
            "[Events]\nSprite,Foreground,Centre,\"particle.png\",320,240\n F,0,100,500,1");
        string cover = Path.Combine(root.CreateSubdirectory("Data/bt").FullName, "45l.jpg");
        File.WriteAllText(cover, "");
        File.WriteAllText(Path.Combine(set.FullName, "draft.osu"), mania[..mania.IndexOf("64,192", StringComparison.Ordinal)]
            .Replace("Mode: 3", "Mode: 2").Replace("BeatmapSetID: 45", "BeatmapSetID: -1"));
        File.WriteAllText(Path.Combine(set.FullName, "failed.osz"), "HTTP/1.1 404 Not Found");
        string md5 = Convert.ToHexString(MD5.HashData(File.ReadAllBytes(chart))).ToLowerInvariant();
        long ticks = File.GetLastWriteTimeUtc(chart).Ticks;

        void WriteDatabase(int build, double stars, string audio = "music.ogg", string folder = "pack")
        {
            using var output = new BinaryWriter(File.Create(db));
            void Text(string value) { output.Write((byte)11); output.Write(value); }
            output.Write(build);
            output.Write(1);
            output.Write(true);
            output.Write(0L);
            Text("user");
            output.Write(1);
            if (build < 20191106) output.Write(0);
            foreach (var value in new[] { "Unit", "", "Sample", "曲目", "Alice", "Hard", audio, md5, "test.osu" })
                Text(value);
            output.Write((byte)4);
            output.Write((short)1);
            output.Write((short)1);
            output.Write((short)0);
            output.Write(ticks);
            foreach (float value in new[] { 8.5f, 4f, 6f, 8.5f }) output.Write(value);
            output.Write(1.4d);
            for (int mode = 0; mode < 4; mode++)
            {
                output.Write(1);
                output.Write((byte)8);
                output.Write(0);
                double rating = mode == 3 ? stars : 1;
                if (build >= 20250107) { output.Write((byte)12); output.Write((float)rating); }
                else { output.Write((byte)13); output.Write(rating); }
            }
            output.Write(1);
            output.Write(1500);
            output.Write(1234);
            output.Write(2);
            output.Write(500d);
            output.Write(0d);
            output.Write(true);
            output.Write(-50d);
            output.Write(200d);
            output.Write(false);
            output.Write(123);
            output.Write(45);
            output.Write(0);
            output.Write(0x06050301);
            output.Write((short)-15);
            output.Write(0.7f);
            output.Write((byte)3);
            Text("source");
            Text("tags");
            output.Write((short)5);
            Text("");
            output.Write(false);
            output.Write(42L);
            output.Write(false);
            Text(folder);
            output.Write(new byte[17]);
            output.Write((byte)24);
            output.Write(1);
        }

        WriteDatabase(20181001, 3.5);
        string custom = set.Parent!.FullName;
        var sources = LibrarySources.Read(root.FullName).MountOsu([custom, db, root.FullName]);
        if (!sources.Roots.SequenceEqual([custom]) || (await ChartScanner.ScanAsync(custom)).StableDatabaseEntries != 1 ||
            (await ChartScanner.ScanAsync(root.CreateSubdirectory("Other").FullName)).StableDatabaseEntries != null)
            throw new Exception("custom stable Songs alias or database ownership");
        using var mount = await LibraryMount.MountAsync(db);
        var first = mount.Snapshot;
        var item = first.Charts.Single(c => c.File.Path == chart);
        if (!first.IsComplete || !mount.Watching || first.StableDatabaseEntries != 1 || first.Sets.Count != 1 ||
            first.StableSync is not { MatchedPaths: 1, AdditionalFiles: 1, DatabaseSummaries: 1 } ||
            first.SkippedFiles.Count != 1 || first.Issues.Count != 0 || item.Background?.Path != cover ||
            !first.Charts.Any(c => c.Metadata is { Format: ChartFormat.OsuCatch, IsEmpty: true }) ||
            item.Sha256 != null || item.Metadata is not { InitialBpm: 120, HoldCount: 1, Osu.StarRating: 3.5,
                Osu.Stable: { Grade: 6, LocalOffsetMs: -15, OnlineOffsetMs: 5, ManiaScrollSpeed: 24 } })
            throw new Exception("stable legacy DB and drafts");
        var details = await item.ReadDetailsAsync();
        if (details.Sha256 == null || details.Metadata.EndTimeMs != 1500 || details.Background?.Path != Path.Combine(set.FullName, "bg,1.jpg"))
            throw new Exception("stable details");
        using (var opened = PlayFiles.Open(item, default))
            if (opened.Chart.Storyboard?.Sprites.Length != 1)
                throw new Exception("shared storyboard from stable summary");
        var changed = new TaskCompletionSource<IndexedChart>(TaskCreationOptions.RunContinuationsAsynchronously);
        mount.Refreshed += result =>
        {
            if (result.IsComplete && result.Charts.FirstOrDefault(c => c.Metadata.Osu?.StarRating == 6.25) is { } updated)
                changed.TrySetResult(updated);
        };
        WriteDatabase(20261118, 6.25, "gone.ogg");
        var updated = await changed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        if (updated.Audio != null || updated.Metadata.AudioName != "gone.ogg" || item.Audio == null)
            throw new Exception("database-only update kept stale audio or mutated the previous snapshot");
        mount.Dispose();
        // Deliver only the database event, regardless of native watcher timing.
        using (var isolated = await LibraryMount.MountAsync(db, autoSync: false))
        {
            string package = Path.Combine(custom, "incoming.osz");
            var unchanged = isolated.Snapshot.Sets.Single();
            using (var zip = System.IO.Compression.ZipFile.Open(package, System.IO.Compression.ZipArchiveMode.Create))
            {
                using var writer = new StreamWriter(zip.CreateEntry("map.osu").Open());
                writer.Write(mania.Replace("Title: Sample", "Title: Package"));
            }
            var withPackage = await isolated.SynchronizeAsync([package], default);
            var addedSet = withPackage.Sets.Single(s => s.Metadata.Title == "Package");
            if (!withPackage.Sets.Any(s => ReferenceEquals(s, unchanged)))
                throw new Exception("root OSZ import revisited unrelated stable folders");
            File.Delete(cover);
            var withoutCover = await isolated.SynchronizeAsync([cover], default);
            if (!withoutCover.Sets.Any(s => ReferenceEquals(s, addedSet)) ||
                withoutCover.Charts.Single(c => c.File.Path == chart).Background != null)
                throw new Exception("stable cover update missed the affected set or reopened the package");
            await CheckThumbnails(root, mania, withoutCover.Charts.Single(c => c.File.Path == chart));
            File.WriteAllText(cover, "");
            File.Delete(package);
            await isolated.SynchronizeAsync([package, cover], default);
            var cached = isolated.Snapshot with { Stable = null, RefreshZipMembers = true };
            var added = root.CreateSubdirectory("maps/new");
            string imported = Path.Combine(added.FullName, "test.osu");
            File.Copy(chart, imported);
            WriteDatabase(20261118, 5.5, folder: "new");
            string loose = Path.Combine(root.CreateSubdirectory("maps/loose").FullName, "extra.osu");
            File.WriteAllText(loose, mania);
            string late = Path.Combine(added.FullName, "late.osu");
            ScanResult? early = null;
            var verifiedImport = await ChartScanner.ScanAsync(db, cached, new StableCatchUp(null, batch =>
            {
                early = batch;
                File.WriteAllText(late, mania);
            }));
            if (early is not { IsComplete: false, RefreshZipMembers: true } ||
                !early.Charts.Any(c => c.File.Path == imported) || !early.Charts.Any(c => c.File.Path == loose) ||
                !verifiedImport.IsComplete || verifiedImport.RefreshZipMembers ||
                !verifiedImport.Charts.Any(c => c.File.Path == late) ||
                !verifiedImport.Charts.Where(c => c.File.Path != late).SequenceEqual(early.Charts) || cached.Charts.Count != 2)
                throw new Exception("provisional stable import or final verification lost a new pack");
            File.Delete(late);
            File.Delete(loose);
            var delta = await isolated.SynchronizeAsync([db], default);
            if (!delta.IsComplete || !delta.Charts.Any(c => c.File.Path == imported && c.Metadata.Osu?.StarRating == 5.5)
                || !delta.Charts.Any(c => c.File.Path == chart))
                throw new Exception("database-only import missed a new folder or dropped an existing loose file");
            File.Delete(imported);
            WriteDatabase(20261118, 5.75, folder: "new");
            var missing = await isolated.SynchronizeAsync([db], default);
            if (missing.Charts.Any(c => c.File.Path == imported)) throw new Exception("deleted summary retained");
            File.Copy(chart, imported);
            WriteDatabase(20261118, 5.25, folder: "new");
            if (!(await isolated.SynchronizeAsync([db], default)).Charts.Any(c => c.File.Path == imported))
                throw new Exception("restored file ignored because its database path was already registered");
            File.Delete(imported);
        }
        WriteDatabase(20261118, 6.25);
        await IndexChecks.RoundTrip(db);
        var fresh = await ChartScanner.ScanAsync(root.FullName);
        if (fresh.StableDatabaseVersion != 20261118 || !fresh.Charts.Any(c => c.Metadata.Osu?.StarRating == 6.25))
            throw new Exception("stable restart");
        // A disk index has summaries but no live database. Only share identical rows.
        var seed = new ScanResult(fresh.Charts, fresh.Issues, fresh.Progress, true);
        var verified = await ChartScanner.ScanAsync(root.FullName, seed);
        if (!ReferenceEquals(verified.Charts.Single(c => c.File.Path == chart).Metadata,
                seed.Charts.Single(c => c.File.Path == chart).Metadata))
            throw new Exception("stable verification duplicated an unchanged summary");
        WriteDatabase(20261118, 4.25);
        var rerated = await ChartScanner.ScanAsync(root.FullName, seed);
        if (rerated.Charts.Single(c => c.File.Path == chart).Metadata.Osu?.StarRating != 4.25)
            throw new Exception("cached summary masked a database rating change");
        File.WriteAllText(chart, mania.Replace("Title: Sample", "Title: Edited"));
        File.SetLastWriteTimeUtc(chart, new(ticks, DateTimeKind.Utc));
        using (var rebuilt = await LibraryMount.MountAsync(db, autoSync: false, seed: fresh, rebuild: true))
        {
            if (!rebuilt.Snapshot.Charts.Any(c => c.Metadata is { Title: "Edited", Osu.Stable: null } &&
                c.Sha256 != null)) throw new Exception("rebuild reused a stale stable summary");
            File.WriteAllText(chart, mania);
            File.SetLastWriteTimeUtc(chart, new(ticks, DateTimeKind.Utc));
            WriteDatabase(20261118, 4.5);
            var restored = await rebuilt.SynchronizeAsync([db], default);
            if (!restored.Charts.Any(c => c.Metadata is { Title: "Sample", Osu.StarRating: 4.5 } &&
                string.Equals(c.OsuMd5, md5, StringComparison.OrdinalIgnoreCase)))
                throw new Exception("same-size local row masked the registered checksum");
        }
        File.AppendAllText(chart, "\n320,192,2500,1,0");
        File.SetLastWriteTimeUtc(chart, new DateTime(ticks + TimeSpan.TicksPerSecond, DateTimeKind.Utc));
        var edited = await ChartScanner.ScanAsync(root.FullName, fresh);
        if (!edited.Charts.Any(c => c.Metadata is { NoteCount: 3, Osu.Stable: null }))
            throw new Exception("stale DB attached to local edit");
        File.Delete(chart);
        var removed = await ChartScanner.ScanAsync(root.FullName, edited);
        if (removed.StableSync?.MissingPaths != 1 || removed.Charts.Any(c => c.File.Path == chart))
            throw new Exception("DB resurrected deleted file");
        File.WriteAllBytes(db, [0]);
        var fallback = await ChartScanner.ScanAsync(root.FullName);
        if (fallback.Charts.Count != 1 || fallback.Issues.Count != 1) throw new Exception("broken DB fallback");
    }
}
