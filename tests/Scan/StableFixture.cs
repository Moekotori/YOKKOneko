using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class StableFixture
{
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

        void WriteDatabase(int build, double stars, string audio = "music.ogg")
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
            Text("pack");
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
            if (!rebuilt.Snapshot.Charts.Any(c => c.Metadata is { Title: "Edited", Osu.Stable: null } &&
                c.Sha256 != null)) throw new Exception("rebuild reused a stale stable summary");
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
