using System.IO.Compression;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Library;

if (args is ["--client-libraries"])
{
    await ClientLibraryChecks.Run();
    return;
}

if (args is [] or ["--pattern-search"])
{
    var temp = Directory.CreateTempSubdirectory("yokko-pattern-search-");
    try { PatternSearchChecks.Run(temp.FullName); }
    finally { temp.Delete(true); }
    if (args.Length > 0) return;
}

if (args is ["--fixture-lazer-writer"])
{
    LiveLazerChecks.WriteFixture();
    return;
}

if (args is ["--first", var source])
{
    await LibraryPerformance.First(source);
    return;
}

if (args is ["--perf", ..])
{
    await LibraryPerformance.Run(args.Length > 1 ? args[1] : null);
    return;
}

if (args is ["--inspect", var directory])
{
    var timer = System.Diagnostics.Stopwatch.StartNew();
    using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
    var progress = new Progress<ScanProgress>(p => { if (p.Examined % 8192 < 80) Console.WriteLine($"{timer.ElapsedMilliseconds}ms {p}"); });
    LibraryMount mounted;
    try { mounted = await LibraryMount.MountAsync(directory, progress, limit.Token); }
    catch (OperationCanceledException) when (limit.IsCancellationRequested)
    {
        Console.WriteLine("Inspection time limit reached.");
        Environment.ExitCode = 2;
        return;
    }
    using var library = mounted;
    var index = library.Snapshot;
    Console.WriteLine($"{timer.ElapsedMilliseconds}ms {index.Progress} sets={index.Sets.Count} collections={index.Collections.Count} watching={library.Watching}");
    Console.WriteLine($"stable={index.StableDatabaseVersion} entries={index.StableDatabaseEntries} matched={index.Charts.Count(c => c.Metadata.Osu?.Stable != null)} stars={index.Charts.Count(c => c.Metadata.Osu?.StarRating > 0)}");
    foreach (var group in index.Charts.GroupBy(c => c.Metadata.Format))
        Console.WriteLine($"{group.Key}: {group.Count()}");
    foreach (var issue in index.Issues.GroupBy(i => i.Reason).Take(5))
        Console.WriteLine($"{issue.Count()} x {issue.Key}");
    if (index.Sets.Sum(s => s.Difficulties.Count) != index.Charts.Count || !index.IsComplete)
        throw new Exception(index.Issues.FirstOrDefault()?.Reason ?? "group mismatch");
    Console.WriteLine($"db summaries={index.Charts.Count(c => c.Sha256 == null)} covers={index.Charts.Count(c => c.Background != null)} audio={index.Charts.Count(c => c.Audio != null)}");
    Console.WriteLine($"{index.StableSync} drafts={index.Charts.Count(c => c.Metadata.IsEmpty)} osz={index.Charts.Count(c => c.Source == ChartSource.Osz)}");
    foreach (var item in index.Charts.GroupBy(c => c.Metadata.Format).Select(group => group.First()))
    {
        var info = await item.ReadMetadataAsync();
        Console.WriteLine($"detail: {info.Format}, {info.Keys}K, {info.NoteCount} notes ({item.Metadata.NoteCount} indexed), OD {info.Osu?.OverallDifficulty}");
    }
    return;
}

static void Check(bool ok, string reason)
{
    if (!ok) throw new InvalidOperationException(reason);
}

const string mania = """
    osu file format v14
    [General]
    Mode: 3
    AudioFilename: music.ogg
    PreviewTime: 1234
    [Metadata]
    Title: Sample
    TitleUnicode: 曲目
    Artist: Unit
    Creator: Alice
    Version: Hard
    BeatmapID: 123
    BeatmapSetID: 45
    [Difficulty]
    CircleSize: 4
    OverallDifficulty: 8.5
    HPDrainRate: 6
    [Events]
    0,0,"bg,1.jpg",0,0
    [TimingPoints]
    0,500,4,2,1,100,1,0
    200,-50,4,2,1,100,0,0
    [HitObjects]
    64,192,500,1,0,0:0:0:0:
    128,192,700,132,0,1500:0:0:0:0:
    """;
const string bms = """
    #TITLE テスト
    #ARTIST Artist
    #PLAYLEVEL 12
    #BPM 120
    #BPM01 240
    #STOP01 48
    #LNOBJ AA
    #WAV01 song.wav
    #STAGEFILE ../outside.png
    #PREVIEW preview.ogg
    #00001:01
    #00011:01AA
    #00016:01
    #00102:0.5
    #00108:01
    #00109:01
    #00159:0101
    #RANDOM 2
    #IF 2
    #00312:01
    #ELSE
    #00213:01
    #ENDIF
    #ENDRANDOM
    """;

var root = Directory.CreateTempSubdirectory("neko-scan-");
try
{
    if (args is [] or ["--osu"])
    {
        await OsuCompatibilityChecks.Run(root.CreateSubdirectory("osu-compatibility"), mania);
        await OsuMountChecks.Run(root.CreateSubdirectory("osu-mounts"), mania);
        await StableFixture.Verify(root.CreateSubdirectory("stable-db"), mania);
        if (args is ["--osu"])
        {
            await LiveLazerChecks.Run();
            return;
        }
    }
    await SearchChecks.Verify(root.CreateSubdirectory("query").FullName);
    await IndexChecks.Run(root.CreateSubdirectory("index"), mania);
    if (args is ["--index"])
    {
        Console.WriteLine("PASS: library search, snapshot recovery and background validation");
        return;
    }
    string path = root.FullName;
    string bme = Path.Combine(path, "sparse.bme");
    File.WriteAllText(bme, "#TITLE Sparse\n#BPM 120\n#00003:F0\n#00111:01");
    var single = await ChartScanner.ScanAsync(bme);
    Check(single.Charts.Single().Metadata is { Keys: 7, NoteCount: 1, EndTimeMs: 1000 }, "BME and hex BPM");
    var songs = root.CreateSubdirectory("custom/set").FullName;
    File.WriteAllText(Path.Combine(path, "osu!.test.cfg"), "BeatmapDirectory = custom");
    File.WriteAllText(Path.Combine(path, "excluded.osu"), mania);
    string chart = Path.Combine(songs, "test.OSU");
    File.WriteAllText(chart, mania);
    File.WriteAllText(Path.Combine(songs, "bg,1.jpg"), "");
    File.WriteAllText(Path.Combine(songs, "standard.osu"), mania.Replace("Mode: 3", "Mode: 0"));
    File.WriteAllText(Path.Combine(songs, "skip.osu"), mania.Replace("Mode: 3", "Mode: 1"));
    File.WriteAllText(Path.Combine(songs, "broken.osu"), "garbage");
    File.WriteAllText(Path.Combine(songs, "test.BML"), bms, CodePagesEncodingProvider.Instance.GetEncoding(932)!);
    File.WriteAllText(Path.Combine(songs, "song.ogg"), "");
    File.WriteAllText(Path.Combine(songs, "preview.ogg"), "");
    File.WriteAllText(Path.Combine(songs, "..", "outside.png"), "");
    string package = Path.Combine(songs, "test.osz");
    using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
    {
        void Add(string name, string content)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(content);
        }
        Add("set/4.osu", mania);
        Add("set/7.osu", mania.Replace("CircleSize: 4", "CircleSize: 7"));
        Add("set/Music.ogg", "");
        Add("../outside.osu", mania);
    }

    using var mount = await LibraryMount.MountAsync(path, autoSync: false);
    var result = mount.Snapshot;
    Check(result.IsComplete && result.Charts.Count == 6 && result.Issues.Count == 2 &&
        result.Progress.Unsupported == 0 && result.Charts.Any(c => c.Metadata.Format == ChartFormat.OsuTaiko),
        $"source isolation: {result.Progress}");
    var local = result.Charts.Single(c => c.File.Path == chart);
    Check(local.Metadata is { Format: ChartFormat.OsuMania, Keys: 4, NoteCount: 2, HoldCount: 1,
        InitialBpm: 120, EndTimeMs: 1500, TitleUnicode: "曲目", BeatmapId: 123, PreviewTimeMs: 1234 }
        && local.Background != null && local.Audio == null, "stable metadata");
    Check(result.Charts.Single(c => c.Metadata.Format == ChartFormat.OsuStandard).Metadata.Keys == null, "standard");
    var fromZip = result.Charts.Where(c => c.Source == ChartSource.Osz).ToArray();
    Check(result.Sets.Count == 3 && result.Sets.Single(s => s.Difficulties[0].Source == ChartSource.Osz)
        .Difficulties.Select(x => x.Metadata.Keys).SequenceEqual([4, 7]), "pack separation and ordering");
    Check((await fromZip[1].ReadMetadataAsync()) is { Keys: 7, PlayableLengthMs: 1000,
        Osu: { OverallDifficulty: 8.5, DrainRate: 6 } }, "archive details");
    Check(fromZip.Length == 2 && fromZip[0].Sha256 == local.Sha256 && fromZip[1].Metadata.Keys == 7
        && fromZip.All(c => c.Audio?.Entry == "set/Music.ogg"), "archive entries");
    var beat = result.Charts.Single(c => c.Metadata.Format == ChartFormat.Bms);
    Check(beat.Metadata is { Title: "テスト", Keys: 7, EndTimeMs: 2750, HasScratch: true,
        NoteCount: 4, ScratchCount: 1, ScratchHolds: 0, HoldCount: 2 } &&
        beat.Preview != null && beat.Audio != null && beat.Background == null,
        "BMS timing, encoding, branches and assets");
    await IndexChecks.RoundTrip(beat.File.Path);

    File.WriteAllText(Path.Combine(songs, "music.ogg"), "");
    File.Delete(package);
    File.WriteAllText(Path.Combine(songs, "new.bms"), "#TITLE New\n#00011:01");
    File.AppendAllText(chart, "\n320,192,1800,1,0");
    var updated = await mount.RefreshAsync();
    Check(updated.Progress.Reused == 3 && updated.Charts.Count == 5 &&
        updated.Charts.Single(c => c.File.Path == chart) is { Audio: not null, Metadata.NoteCount: 3 }
        && local.Metadata.NoteCount == 2, "immutable incremental refresh");
    Check((await mount.RefreshAsync()).Progress.Reused == 5, "repeat refresh");
    var snapshot = mount.Snapshot;
    using var cancel = new CancellationTokenSource();
    try
    {
        await mount.RefreshAsync(new CancelOnReport(cancel), cancel.Token);
        throw new Exception("Cancellation ignored.");
    }
    catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
    Check(ReferenceEquals(mount.Snapshot, snapshot), "cancelled refresh");
    Directory.Move(Path.Combine(path, "custom"), Path.Combine(path, "offline"));
    Check(!(await mount.RefreshAsync()).IsComplete && ReferenceEquals(mount.Snapshot, snapshot), "offline mount");
    mount.Dispose();
    Check(File.Exists(Path.Combine(path, "offline/set/test.OSU")), "source preserved");

    await LazerFixture.Verify(root.CreateSubdirectory("lazer").FullName);
    await SyncFixture.Verify(root.CreateSubdirectory("stable"), mania);
    Console.WriteLine("PASS: library search, snapshot recovery, BMS, stable, OSZ, lazer, incremental mount and cancellation");
}
finally
{
    root.Delete(true);
}

sealed class CancelOnReport(CancellationTokenSource source) : IProgress<ScanProgress>
{
    public void Report(ScanProgress value) => source.Cancel();
}
