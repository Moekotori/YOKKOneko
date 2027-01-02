using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library;
using YokkoNeko.Library.Replays;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class ReplayLibraryChecks
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception("Replay library: " + reason);
    }

    public static async Task Sample(string profile, string directory)
    {
        var all = (await ChartScanner.ScanAsync(directory)).Charts;
        var charts = all.Where(PlayFiles.Supported).ToArray();
        Task<ReplayImport> Scan() => new ReplayLibrary(profile).RefreshAsync(charts, [directory], [], true, false, null, default);
        var initial = await Scan();
        var again = await Scan();
        var shelf = again.Shelf;
        Console.WriteLine($"{charts.Length} charts, {initial.Added} imported, {initial.Skipped} skipped, " +
            $"{shelf.Ready} ready, {shelf.Count - shelf.Ready} pending, {again.Added} new on restart");
        foreach (var error in initial.Errors) Console.WriteLine(error[(error.IndexOf('·') + 1)..]);
        foreach (var pending in shelf.Page(ReplayFilter.Pending, -1, "", 0, 5).Rows)
        {
            var found = all.FirstOrDefault(c => pending.Header.ChartKey.Equals(c.OsuMd5 ?? c.Metadata.ReplayKey ?? c.Sha256,
                StringComparison.OrdinalIgnoreCase));
            Console.WriteLine(found == null ? "Missing original chart" : $"Pending {found.Metadata.Format} {found.Metadata.Keys}K, " +
                $"status {pending.Status}, supported {PlayFiles.Supported(found)}, audio {Path.GetExtension(found.Metadata.AudioName)}, " +
                $"available {found.Audio != null}, notes {found.Metadata.NoteCount}, highest input {pending.Header.RequiredLanes}");
        }
        Check(shelf.Ready > 0 && initial.Shelf.Ready == shelf.Ready && again.Added == 0, "real library rescan");
        var clock = new Clock();
        await using var audio = new AudioSession(clock);
        int finished = 0, virtualTracks = 0, recordedScores = 0, invalidCharts = 0;
        long total = 0;
        var budget = System.Diagnostics.Stopwatch.StartNew();
        var rows = shelf.Page(ReplayFilter.Ready, -1, "", 0, 50).Rows
            .Concat(shelf.Page(ReplayFilter.Ready, -1, "", 50, 50).Rows);
        foreach (var row in rows)
        {
            if (budget.ElapsedMilliseconds > 6000) break;
            var (index, replay) = ReplayFiles.Open(row.File, charts, row.Chart, default);
            PlayChart notes;
            try { notes = PlayFiles.ReadNotes(charts[index], default); }
            catch (InvalidDataException error)
            {
                Console.WriteLine($"Invalid chart {charts[index].File.Path}: {error.Message}");
                invalidCharts++;
                continue;
            }
            if (charts[index].Audio == null && notes.Bms.Keys == 0)
            {
                using var lease = PlayFiles.Open(charts[index], default, storyboard: false);
                Check(lease.VirtualDurationMs > 0 && lease.AudioPath == "", "virtual clock");
                virtualTracks++;
            }
            var play = new PlaySession(notes, audio, new("sample", 0, "", 48000, 0), replay: replay);
            await play.StartAsync(false, default);
            play.Tick(clock.At(notes.EndMs + 5000), 1000);
            Check(index == row.Chart && play.Finished && play.Judge.Result.Count == play.Judge.Total &&
                !play.CanRecord, "real replay playback");
            finished++;
            if (row.Header.Summary is { Score: > 0 }) recordedScores++;
            total += play.Judge.Total;
            await play.StopAsync();
        }
        Console.WriteLine($"Rejudged {finished}/{shelf.Ready}, {total} judgements, {virtualTracks} virtual tracks, " +
            $"{recordedScores} original scores, {budget.ElapsedMilliseconds} ms");
        Check(invalidCharts == 0 && finished > 0, "all sampled charts open");
    }

    public static async Task Run(string root, IndexedChart[] charts, string etterna)
    {
        string profile = Path.Combine(root, "profile");
        var game = Directory.CreateDirectory(Path.Combine(root, "client")).FullName;
        var songs = Directory.CreateDirectory(Path.Combine(game, "Songs")).FullName;
        File.WriteAllText(Path.Combine(game, "osu!.exe"), "");
        string Copy(string name, string target)
        {
            string path = Path.GetFullPath(Path.Combine(game, target));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(Path.Combine(root, name), path);
            return path;
        }
        string stable = Copy("test.OSR", "Data/r/a.osr");
        string duplicate = Copy("test.OSR", "Replays/exported.osr");
        string quaver = Copy("test.qr", "Replays/2026/take.qr");
        Copy("test.mr", "Replay/mania.mr");
        Copy(etterna, "Save/InputData/" + etterna);
        Copy("wrong.osr", "Replays/invalid.osr");
        Copy("bad.osr", "Songs/not-a-replay-directory.osr");

        var dropped = DroppedFiles.Identify([quaver, stable, quaver, duplicate], default);
        Check(dropped.Replays.SequenceEqual([quaver, stable, duplicate]) && dropped.Skipped == 0, "multi-file drop");
        var folder = DroppedFiles.Identify([Path.Combine(game, "Replays")], default);
        Check(folder.Replays.Length == 1 && folder.Songs.Length == 0, "folder drop");
        var location = ReplayLocations.Discover([songs, game], false);
        Check(location.Files.Count == 6 && location.Unavailable == 0, "known parent folders only");
        var pack = Copy("a.osu", "Songs/Example/a.osu");
        var custom = Copy("lazer.osr", "alternate/2026/record.osr");
        var added = ReplayLocations.Discover([pack], false, folders: [Path.Combine(game, "alternate")]);
        Check(added.Files.Count == 7 && added.Files.Any(file => file.Path == custom), "relative and custom locations");
        var steam = Directory.CreateDirectory(Path.Combine(root, "Steam", "steamapps"));
        var pool = Path.Combine(root, "My Game Library");
        var installation = Directory.CreateDirectory(Path.Combine(pool, "steamapps", "common", "Quaver"));
        var moved = Copy("test.qr", "Custom recordings/take.qr");
        Copy("test.OSR", "Custom recordings/unrelated.osr");
        File.WriteAllText(Path.Combine(steam.FullName, "libraryfolders.vdf"),
            "\"libraryfolders\"\n{\n\"1\"\n{\n\t\"path\"\t\"" + pool.Replace(@"\", @"\\") + "\"\n}\n}");
        File.WriteAllText(Path.Combine(installation.FullName, "quaver.cfg"),
            $"[Config]\nReplayDirectory = {Path.GetDirectoryName(moved)}\n");
        var redirected = ReplayLocations.Discover([steam.Parent!.FullName], false);
        Check(redirected.Files.Single().Path == moved, "Quaver in a custom Steam library with moved replay directory");
        var extras = new ReplayLibrary(Path.Combine(root, "custom"));
        var folders = new[] { Path.Combine(game, "alternate") };
        var off = await extras.RefreshAsync(charts, [], [], false, false, null, default, folders);
        var on = await extras.RefreshAsync(charts, [], [], true, false, null, default, folders);
        Check(off.Shelf.Count == 0 && on.Added == 1 && on.Shelf.Ready == 1, "discovery preference");
        var extraFile = on.Shelf.Page(ReplayFilter.All, -1, "", 0, 1).Rows[0].File;
        File.WriteAllText(extraFile, "bad copy");
        var repaired = await extras.RefreshAsync(charts, [], [], true, false, null, default, folders);
        Check(repaired.Shelf.Ready == 1 && File.ReadAllBytes(extraFile).SequenceEqual(File.ReadAllBytes(custom)),
            "repair changed copy from external source");
        File.Delete(extraFile);
        Check((await extras.RefreshAsync(charts, [], [], false, false, null, default)).Shelf.Count == 0,
            "missing copy must not appear playable");

        var library = new ReplayLibrary(profile.Replace(Path.DirectorySeparatorChar, '/') + "/.");
        var pending = await library.RefreshAsync([], [songs], [], true, false, null, default);
        Check(pending is { Added: 4, Duplicates: 1, Skipped: 1, Shelf: { Ready: 0, Count: 4 } },
            "unmatched, invalid and duplicate separation");
        Check(pending.Shelf.Page(ReplayFilter.Pending, -1, "demo Malody", 0, 1).Rows.Single().Difficulty == "4K",
            "unmatched replay keeps its own title and difficulty");
        Check(pending.Shelf.Page(ReplayFilter.Pending, -1, "Quaver", 0, 1).Rows.Single().Header.Summary is
            { Score: 954321, Combo: 654 }, "Quaver score metadata");
        var first = await library.RefreshAsync(charts, [songs], [], true, false, null, default);
        Check(first is { Added: 0, Duplicates: 5, Skipped: 1, Shelf.Ready: 4 }, "rescan and match");
        var page = first.Shelf.Page(ReplayFilter.Ready, -1, "Tester Stable", 0, 1);
        Check(page.Total == 1 && page.Rows[0].Header.Events == 4 && page.Rows[0].File != stable &&
            page.Rows[0].Header.Summary is { Score: 987654, Combo: 1234 }, "search, source score and copies");
        int index = page.Rows[0].Chart;
        Check(first.Shelf.ForChart(index) == 1 && first.Shelf.Page(ReplayFilter.Current, index, "", 0, 6).Total == 1,
            "current difficulty");
        File.Delete(stable);
        File.Delete(duplicate);
        var manifest = Path.Combine(profile, "imported-replays", "index-v1.jsonl");
        var legacyRows = File.ReadAllLines(manifest).Select(line =>
        {
            var entry = System.Text.Json.Nodes.JsonNode.Parse(line)!;
            entry["Header"]?["Summary"]?.AsObject().Remove("Accuracy");
            return entry.ToJsonString();
        }).ToArray();
        File.WriteAllLines(manifest, legacyRows);
        var reopened = await new ReplayLibrary(profile).RefreshAsync(charts, [], [], false, false, null, default);
        Check(reopened.Shelf.Ready == 4 && ReplayFiles.Open(page.Rows[0].File, charts, -1, default).Index == index,
            "restart without client installed");
        var restored = reopened.Shelf.Recordings(index)!.Page([], false, 0, 1).Rows.Single();
        Check(restored.DisplayGrade == "D" && restored.Recording!.Header.Summary!.Accuracy ==
            page.Rows[0].Header.Summary!.Accuracy && restored.Score == 987654,
            "cached osu grade uses recorded judgements, independent of raw score");
        var quaverRow = reopened.Shelf.Page(ReplayFilter.Ready, -1, "Quaver", 0, 1).Rows.Single();
        Check(new Standing(null, quaverRow, false).DisplayGrade == "S", "cached Quaver accuracy is a percentage");

        var localId = new ReplayStore(profile).Save(SongHistory.Identity(charts[index]), ChartFormat.OsuMania,
            4, -37, JudgementProfile.Preset(JudgeStyle.OsuStable), ManiaModSet.Empty,
            [new(120.375, 2, true), new(240, 2, false)], new(980000, 11, "Demo", "4K"), 1711111111);
        string local = Path.Combine(profile, "replays", localId + ".ynr");
        var withLocal = await library.RefreshAsync(charts, [], [local], false, false, null, default);
        Check(withLocal.Single is { Local: true } && withLocal.Shelf.ForChart(index) == 2 &&
            withLocal.Shelf.Page(ReplayFilter.Local, -1, "", 0, 6).Total == 1, "local without duplicate copy");
        var recordings = withLocal.Shelf.Recordings(index)!;
        var saved = new LocalScore("demo", 980000, 0.98, 11, 1711111111, "") { ReplayId = localId };
        var latest = new LocalScore("demo", 960000, 0.96, 18, 2100000000, "");
        var combined = recordings.Page([saved, latest], false, 0, 8);
        Check(combined.Total == 3 && combined.Rows[0].Recording?.Game == "osu!mania" &&
            combined.Rows[0].Score == 987654 && combined.Rows[0].DisplayGrade == "D" && !combined.Rows[0].Best &&
            combined.Rows[1].Local == saved && combined.Rows[1].Best &&
            combined.Rows[2].Local == latest, "ranked imports, linked YNR shown once and local PB retained");
        Check(recordings.Page([saved, latest], true, 0, 1).Rows.Single().Local == latest &&
            recordings.Page([saved, latest], false, 1, 1).Rows.Single().Best, "combined recent and paged standings");
        var importedOnly = recordings.Page([], false, 1, 1);
        Check(importedOnly.Total == 2 && importedOnly.Rows.Single().Recording?.Local == true &&
            recordings.Page([], true, 2, 8).Rows.Length == 0, "recording-only history page and end boundary");
        Check(recordings.Page([], false, 0, 8).Total == 2 && recordings.CanRace(page.Rows[0].File) &&
            !recordings.CanRace(local), "standalone recording and chart-scoped rival selection");
        await CheckLocalRecovery(profile, charts, index, local, saved);
        var native = ReplayFiles.Open(local, charts, -1, default).Replay;
        Check(native.RecordedOffsetMs == -37 && native.UsesChartTime && native.Inputs[0].TimeMs == 120.375,
            "portable YNR timeline");
        string outside = Path.Combine(game, "Replays", "import.ynr");
        File.Copy(local, outside);
        var portable = await new ReplayLibrary(Path.Combine(root, "portable")).RefreshAsync(charts, [], [outside],
            false, false, null, default);
        Check(portable.Single is { Local: false, Status: ReplayStatus.Ready } &&
            portable.Single.Header.Summary is { Score: 980000, Combo: 11 } && portable.Single.Played == 1711111111 &&
            ReplayFiles.Open(portable.Single.File, charts, -1, default).Replay.RecordedOffsetMs == -37, "import YNR");
        var invalid = File.ReadAllBytes(outside);
        invalid[14] ^= 5;
        File.WriteAllBytes(outside, invalid);
        var damaged = await library.RefreshAsync(charts, [], [outside], false, false, null, default);
        Check(damaged is { Skipped: 1, Single: null } && damaged.Shelf.Count == 5, "integrity failure isolated");

        var legacy = Path.Combine(root, "legacy.ykr");
        File.WriteAllText(legacy, JsonSerializer.Serialize(new
        {
            schemaVersion = 2, ruleset = "mania", beatmapFingerprint = new string('b', 64),
            sourceHash = charts[index].OsuMd5, keyCount = 4, judgementMode = "Etterna", etternaJustice = 6,
            modConfiguration = new { schemaVersion = 1, mods = new object[] { } },
            inputs = new[] { new { lane = 2, isPressed = true, timeMilliseconds = 125.25 },
                new { lane = 2, isPressed = false, timeMilliseconds = 140.5 } }
        }));
        var old = ReplayFiles.Open(legacy, charts, -1, default);
        Check(old.Index == index && old.Replay.Profile == new JudgementProfile(JudgeStyle.Etterna, 6) &&
            old.Replay.UsesChartTime && old.Replay.Inputs[1].TimeMs == 140.5, "legacy YOKKO");
        await InterruptedImport(root, charts, legacy);
        File.WriteAllText(Path.Combine(profile, "imported-replays", "index-v1.jsonl"), "{invalid\n");
        var recovered = await new ReplayLibrary(profile).RefreshAsync(charts, [], [], false, false, null, default);
        Check(recovered.Shelf.Ready == 5, "rebuild a damaged manifest");
        Check(!File.Exists(Path.Combine(profile, "scores.jsonl")), "import must not grant scores");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        try
        {
            await library.RefreshAsync(charts, [songs], [], true, false, null, cancellation.Token);
            throw new Exception("Cancelled scan unexpectedly succeeded");
        }
        catch (OperationCanceledException) { }
        Console.WriteLine("Replay discovery, persistence, matching and deduplication passed");
    }

    private static async Task InterruptedImport(string root, IndexedChart[] charts, string legacy)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "incoming")).FullName;
        var destination = Path.Combine(root, "interrupted");
        var data = File.ReadAllText(legacy);
        for (int i = 0; i < 37; i++)
            File.WriteAllText(Path.Combine(folder, i + ".ykr"), data + new string(' ', i));
        using var stop = new CancellationTokenSource();
        var progress = new FirstPage(stop);
        try
        {
            await new ReplayLibrary(destination).RefreshAsync(charts, [], [], true, false, progress,
                stop.Token, [folder]);
            throw new Exception("Replay scan did not publish until the end");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        Check(progress.Shelf is { Ready: > 0 and < 37 } &&
            File.Exists(Path.Combine(destination, "imported-replays", "index-v1.jsonl")), "first batch saved");
        var first = progress.Shelf!.Ready;
        var resumed = await new ReplayLibrary(destination).RefreshAsync(charts, [], [], true, false,
            null, default, [folder]);
        Check(resumed.Added == 37 - first && resumed.Duplicates == first && resumed.Shelf.Ready == 37 &&
            progress.Shelf.Ready == first, "resume from partial import with immutable first page");
    }

    private static async Task CheckLocalRecovery(string profile, IndexedChart[] charts, int index,
        string local, LocalScore saved)
    {
        string archive = Path.Combine(profile, "imported-replays");
        string manifest = Path.Combine(archive, "index-v1.jsonl");
        var lines = File.ReadAllLines(manifest);
        int at = Array.FindIndex(lines, line => line.Contains(Path.GetFileName(local)));
        var entry = System.Text.Json.Nodes.JsonNode.Parse(lines[at])!;
        string copy = Path.Combine(archive, entry["Digest"]!.GetValue<string>() + ".ynr");
        File.Copy(local, copy);
        entry["Local"] = false;
        entry["Stored"] = File.GetLastWriteTimeUtc(copy).Ticks;
        lines[at] = entry.ToJsonString();
        File.WriteAllLines(manifest, lines);
        foreach (bool recover in new[] { false, true })
        {
            if (recover) File.Delete(manifest);
            var result = await new ReplayLibrary(profile).RefreshAsync(charts, [], [], false, false, null, default);
            var rows = result.Shelf.Recordings(index)!.Page([saved], false, 0, 8);
            Check(result.Shelf.Page(ReplayFilter.Local, index, "", 0, 1).Rows.Single().File == Path.GetFullPath(local)
                && rows.Total == 2 && rows.Rows[1].Local == saved && File.Exists(copy),
                "Prefer the linked local trace to a stale imported copy, including after cache recovery");
        }
    }

    private sealed class FirstPage(CancellationTokenSource stop) : IProgress<ReplayProgress>
    {
        public ReplayShelf? Shelf { get; private set; }

        public void Report(ReplayProgress value)
        {
            if (value.Available == null) return;
            Shelf = value.Available.Shelf;
            stop.Cancel();
        }
    }
}
