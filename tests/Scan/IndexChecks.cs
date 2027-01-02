using System.IO.Compression;
using YokkoNeko.Library;
using YokkoNeko.Library.Index;
using YokkoNeko.Library.Selection;

internal static class IndexChecks
{
    private static void Check(bool ok, string test)
    {
        if (!ok) throw new InvalidOperationException("Index: " + test);
    }

    // Used with both the stable and Realm fixtures. Preserve database-only fields
    // and collection references without keeping a handle to the original database.
    public static async Task RoundTrip(string path)
    {
        var profile = Directory.CreateTempSubdirectory("neko-roundtrip-");
        try
        {
            var sources = LibrarySources.Read(profile.FullName).Select(path);
            SongSnapshot first;
            using (var cold = await MountedSongs.OpenAsync(profile.FullName, sources, ""))
                first = cold.Read(null);
            Check(first.Songs.Charts.Length > 0, "empty database fixture");
            var focus = SongHistory.Identity(first.Songs.Charts[0]);
            using var warm = await MountedSongs.OpenAsync(profile.FullName, sources, "", mode: LibraryOpenMode.Browse);
            var next = warm.Read(focus);
            Check(next.Reused > 0 && next.Focus == 0 && next.Songs.Charts.SequenceEqual(first.Songs.Charts) &&
                next.Songs.Packs.Select(p => (p.Kind, p.Name, p.Four, p.Seven))
                    .SequenceEqual(first.Songs.Packs.Select(p => (p.Kind, p.Name, p.Four, p.Seven))),
                "round-trip lost metadata or pack membership");
            _ = await next.Songs.Charts[0].ReadMetadataAsync();
            await warm.Validation.WaitAsync(TimeSpan.FromSeconds(3));
            Check(!warm.Changed, "unchanged validation reset the selection");
        }
        finally { profile.Delete(true); }
    }

    public static async Task Run(DirectoryInfo root, string mania)
    {
        await BmsIndexChecks.Run(root.CreateSubdirectory("BmsMigration"), mania);
        var source = root.CreateSubdirectory("Charts");
        string profile = root.CreateSubdirectory("Profile").FullName;
        string file = Path.Combine(source.FullName, "extra.osu");
        var packs = source.CreateSubdirectory("Packs");
        string archive = Path.Combine(packs.FullName, "Duo.zip");
        string sibling = Path.Combine(packs.FullName, "added.osu");
        File.WriteAllText(file, mania);
        File.WriteAllText(Path.Combine(source.FullName, "music.ogg"), "");
        File.WriteAllText(Path.Combine(packs.FullName, "music.ogg"), "");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        {
            using var stream = zip.CreateEntry("songs.osz", CompressionLevel.NoCompression).Open();
            using var inner = new ZipArchive(stream, ZipArchiveMode.Create);
            inner.CreateEntry("music.ogg");
            for (int i = 0; i < 513; i++)
            {
                using var writer = new StreamWriter(inner.CreateEntry($"{i}.osu").Open());
                writer.Write(mania.Replace("Title: Sample", $"Title: Track {i:D3}")
                    .Replace("BeatmapSetID: 45", $"BeatmapSetID: {1000 + i}")
                    .Replace("BeatmapID: 123", $"BeatmapID: {2000 + i}"));
            }
        }
        var sources = LibrarySources.Read(profile).Select(source.FullName);
        var progress = new LibraryProgress();
        string focus;
        using (var cold = await MountedSongs.OpenAsync(profile, sources, "", progress: progress))
        {
            var first = cold.Read(null);
            Check(first.Warning == null && first.Songs.Four == 514 && first.Songs.Seven == 0 &&
                progress.Examined == 514, "initial scan progress and totals");
            focus = SongHistory.Identity(first.Songs.Charts[^1]);
        }
        string cache = Directory.GetFiles(Path.Combine(profile, "index"), "*.ynlib").Single();
        var stamp = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(cache, stamp);
        stamp = File.GetLastWriteTimeUtc(cache);
        using (File.Open(archive, FileMode.Open, FileAccess.Read, FileShare.None))
        using (var warm = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse))
        {
            var view = warm.Read(focus);
            Check(view.Songs.Charts[^1].Audio is { } audio &&
                ReferenceEquals(audio, view.Songs.Charts[^2].Audio), "reuse identical nested audio references");
            var pack = view.Songs.QueryPacks("duo track 512 key=4", 4, PackKind.Archive).Single();
            Check(view.Focus == 513 && view.Reused == 514 && pack is { Four: 1, Songs.Length: 1 } &&
                view.Songs.Charts[pack.Songs[0].Charts[0]].File.Container == "songs.osz", "nested pack after reload");
            Check(view.Songs.QueryPacks("id=2512", 0, PackKind.Archive) is [{ Four: 1 }] &&
                view.Songs.QueryPacks("keys=7", 0, PackKind.All).Length == 0, "numeric pack filters");
            await warm.Validation.WaitAsync(TimeSpan.FromSeconds(3));
            Check(!warm.Changed && File.GetLastWriteTimeUtc(cache) == stamp, "unchanged archive reopened or rewritten");
            File.WriteAllText(sibling, mania.Replace("Title: Sample", "Title: Zulu"));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            while (!warm.PrepareUpdate()) await Task.Delay(5, timeout.Token);
            var delta = warm.Read(focus);
            Check(delta is { Warning: null, Reused: 514, Songs.Charts.Length: 515 } &&
                delta.Songs.Charts[^1].Metadata.Title == "Zulu", "sibling edit reopened the locked archive");
            string patch = cache + ".delta";
            Check(File.GetLastWriteTimeUtc(cache) == stamp && new FileInfo(patch).Length < new FileInfo(cache).Length,
                "small import replaced the entire cache");
            var restored = SongIndexCache.Read(profile, source.FullName, default)!;
            Check(new SongIndex(restored).Charts.SequenceEqual(delta.Songs.Charts), "delta restore changed the list");
            string second = Path.Combine(packs.FullName, "second.osu");
            File.WriteAllText(second, mania.Replace("Title: Sample", "Title: Aardvark")
                .Replace("BeatmapSetID: 45", "BeatmapSetID: 46"));
            while (!warm.PrepareUpdate()) await Task.Delay(5, timeout.Token);
            var twice = warm.Read(focus);
            var restart = SongIndexCache.Read(profile, source.FullName, default)!;
            Check(twice.Songs.Charts.Length == 516 && twice.Songs.Charts[0].Metadata.Title == "Aardvark" &&
                new SongIndex(restart).Charts.SequenceEqual(twice.Songs.Charts) && File.GetLastWriteTimeUtc(cache) == stamp,
                "successive imports were not cumulative");
            var bytes = File.ReadAllBytes(patch);
            bytes[^1] ^= 1;
            File.WriteAllBytes(patch, bytes);
            Check(SongIndexCache.Read(profile, source.FullName, default)?.Charts.Count == 514,
                "corrupt update did not fall back to the full snapshot");
            bytes[^1] ^= 1;
            File.WriteAllBytes(patch, bytes);
            File.Delete(second);
        }
        File.Delete(sibling);
        File.WriteAllText(file, mania.Replace("Title: Sample", "Title: Revised"));
        using (var update = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse))
        {
            var before = update.Read(focus);
            await update.Validation.WaitAsync(TimeSpan.FromSeconds(3));
            Check(update.Changed, "background modification missed");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            while (!update.PrepareUpdate()) await Task.Delay(1, timeout.Token);
            var after = update.Read(focus);
            Check(before.Songs.Charts[0].Metadata.Title == "Aardvark" && before.Songs.Charts[1].Metadata.Title == "Sample"
                && after.Songs.Charts[0].Metadata.Title == "Revised"
                && after.Focus == 513 && after.Reused == 513 && !update.Changed, "atomic replacement or focus");
            _ = PlayFiles.ReadNotes(after.Songs.Charts[^1], default);
        }

        // The name, size and mtime of local charts are unchanged. Resolve missing audio again.
        File.Delete(Path.Combine(source.FullName, "music.ogg"));
        using (var changed = await MountedSongs.OpenAsync(profile, sources, ""))
        {
            var all = changed.Read(null).Songs.Charts;
            var local = all.Single(c => c.File.Path == file);
            Check(all.Length == 514 && local.Audio == null && TrackFiles.PreviewSource(local) == local.File,
                "missing osu! audio should switch to the map's own timeline");
        }
        File.Delete(archive);
        File.WriteAllText(Path.Combine(source.FullName, "music.ogg"), "");
        using (var smaller = await MountedSongs.OpenAsync(profile, sources, ""))
            Check(smaller.Read(null).Songs.Charts is [{ Audio: not null }], "deleted package or restored track");

        // Spoil a payload byte without changing the file length. Fall back to the source.
        byte[] damaged = File.ReadAllBytes(cache);
        damaged[^1] ^= 1;
        File.WriteAllBytes(cache, damaged);
        using (var repaired = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse))
            Check(repaired.Read(null) is { Reused: 0, Songs.Charts.Length: 1 }, "corrupt file accepted");
        File.WriteAllBytes(cache, [1, 2, 3]);
        using (var truncated = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse))
            Check(truncated.Read(null).Reused == 0 && new FileInfo(cache).Length > 40, "torn file not rebuilt");

        var timestamp = File.GetLastWriteTimeUtc(file);
        File.WriteAllText(file, mania.Replace("Title: Sample", "Title: Changed"));
        File.SetLastWriteTimeUtc(file, timestamp);
        using (var rebuilt = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Rebuild))
            Check(rebuilt.Read(null) is { Reused: 0, Songs.Charts: [{ Metadata.Title: "Changed" }] },
                "manual rebuild reused a same-size, same-timestamp edit");

        string original = source.FullName;
        source.MoveTo(Path.Combine(root.FullName, "Offline"));
        using (var offline = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse))
        {
            Check(offline.Read(null).Reused == 1, "missing warm snapshot");
            await offline.Validation.WaitAsync(TimeSpan.FromSeconds(3));
            Check(offline.Changed && offline.Read(null) is { Warning: not null, Songs.Charts.Length: 1 },
                "disconnected drive replaced the last good index");
        }
        source.MoveTo(original);
        var cancelled = await MountedSongs.OpenAsync(profile, sources, "", mode: LibraryOpenMode.Browse);
        cancelled.Read(null);
        cancelled.Dispose();
        await cancelled.Validation.WaitAsync(TimeSpan.FromSeconds(3));
        Check(!Directory.EnumerateFiles(Path.Combine(profile, "index"), "*.tmp").Any(), "leaked temporary index");
    }
}
