using System.Security.Cryptography;
using YokkoNeko.Library;

internal static class SyncFixture
{
    public static async Task Verify(DirectoryInfo stable, string mania)
    {
        var songs = stable.CreateSubdirectory("Songs");
        var primary = songs.CreateSubdirectory("one");
        string first = Path.Combine(primary.FullName, "base.osu");
        File.WriteAllText(first, mania);
        string other = Path.Combine(songs.CreateSubdirectory("other").FullName, "same-title.osu");
        File.WriteAllText(other, mania.Replace("BeatmapSetID: 45", "BeatmapSetID: 46"));
        string checksum = Convert.ToHexString(MD5.HashData(File.ReadAllBytes(first))).ToLowerInvariant();

        void WriteCollection(string name)
        {
            using var output = new BinaryWriter(File.Create(Path.Combine(stable.FullName, "collection.db")));
            output.Write(20250101);
            output.Write(1);
            output.Write((byte)11);
            output.Write(name);
            output.Write(2);
            output.Write((byte)11);
            output.Write(checksum);
            output.Write((byte)11);
            output.Write(new string('f', 32));
        }

        WriteCollection("收藏");
        using var mount = await LibraryMount.MountAsync(songs.FullName);
        var initial = mount.Snapshot;
        if (!mount.Watching || initial.Sets.Count != 2 || initial.Collections.Single().Charts.Single().File.Path != first ||
            initial.Collections.Single().MissingMd5.Count != 1) throw new Exception("stable collection or watcher");

        async Task<ScanResult> Change(Action write, Func<ScanResult, bool> expected)
        {
            var done = new TaskCompletionSource<ScanResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Observe(ScanResult result)
            {
                if (result.IsComplete && expected(result)) done.TrySetResult(result);
            }
            mount.Refreshed += Observe;
            try
            {
                write();
                return await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
            }
            finally { mount.Refreshed -= Observe; }
        }

        string extra = Path.Combine(primary.FullName, "new.osu");
        var added = await Change(() =>
        {
            File.WriteAllText(extra, mania.Replace("CircleSize: 4", "CircleSize: 7"));
            File.WriteAllText(Path.Combine(primary.FullName, "music.ogg"), "");
            WriteCollection("updated");
        }, r => r.Charts.Count == 3 && r.Collections.Single().Name == "updated");
        if (added.Sets.Count != 2 || added.Charts.Count(c => c.Audio != null) != 2 ||
            !ReferenceEquals(initial.Charts.Single(c => c.File.Path == other), added.Charts.Single(c => c.File.Path == other)))
            throw new Exception($"delta: {added.Progress}, {added.Sets.Count} sets, {added.Charts.Count(c => c.Audio != null)} audio");

        await Change(() => File.WriteAllText(extra, mania.Replace("Title: Sample", "Title: Edited")),
            r => r.Charts.Any(c => c.Metadata.Title == "Edited"));
        await Change(() => File.Delete(first), r => r.Charts.Count == 2 && r.Collections.Single().MissingMd5.Count == 2);
        await Change(() => primary.MoveTo(Path.Combine(songs.FullName, "renamed")),
            r => r.Charts.Any(c => c.File.Path.EndsWith(Path.Combine("renamed", "new.osu"))));
        mount.Dispose();
        if (mount.Watching) throw new Exception("watcher leak");
    }
}

