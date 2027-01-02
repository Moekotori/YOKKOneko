using System.IO.Compression;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

internal static class OjnChecks
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception("OJN " + why);
    }

    public static async Task Run()
    {
        var root = Directory.CreateTempSubdirectory("yokko-ojn-");
        try
        {
            OggSlots();
            var bytes = OjnFixture.Chart();
            var bank = OjnFixture.Bank();
            string path = Path.Combine(root.FullName, "set.OJN");
            File.WriteAllBytes(path, bytes);
            var scan = await ChartScanner.ScanAsync(path);
            Check(scan.Sets is [{ Difficulties.Count: 3 }] && scan.Charts.All(PlayFiles.IsVirtual), "silent standalone");
            using (var silent = PlayFiles.Open(scan.Charts[0], default))
                Check(silent.VirtualDurationMs > 0 && silent.SamplePaths.All(string.IsNullOrEmpty), "silent clock");
            File.WriteAllBytes(Path.Combine(root.FullName, "kit.ojm"), bank);
            var local = (await ChartScanner.ScanAsync(root.FullName)).Charts.First();
            using (var play = PlayFiles.Open(local, default))
                Check(play.MusicRendered && File.ReadAllBytes(play.AudioPath).AsSpan().StartsWith("RIFF"u8), "local PCM");

            string zip = Path.Combine(root.FullName, "demo.zip");
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                using (var entry = archive.CreateEntry("songs/pack.OJN").Open()) entry.Write(bytes);
                using (var entry = archive.CreateEntry("songs/KIT.OJM").Open()) entry.Write(bank);
            }
            var index = new SongIndex(await ChartScanner.ScanAsync(zip));
            Check(index.Groups.Length == 1 && index.Seven == 3 &&
                index.Query("format=O2Jam 7k", 0, SongShelf.All, SongOrder.Title, new(root.FullName)).Single().Charts.Length == 3 &&
                index.Charts.Select(SongHistory.Identity).Distinct().Count() == 3, "ZIP, search and identity");
            foreach (var item in index.Charts)
            {
                int i = item.Metadata.DifficultyIndex;
                Check(item.Metadata is { Title: "테스트", InitialBpm: 120, NoteCount: 3, HoldCount: 1 } &&
                    item.Background != null && SongArtwork.Read(item.Background, default).AsSpan().SequenceEqual(ChartReader.OjnCover(bytes)),
                    "metadata and cover");
                var notes = PlayFiles.ReadNotes(item, default);
                Check(notes.Lane(i)[0].StartMs == 250 && notes.Lane(3)[0] is { StartMs: 500, EndMs: 1500 } &&
                    notes.Lane(6)[0].StartMs == 2000 && notes.Timing.NextBar(1501) == 2000 &&
                    notes.Timing.PeriodAt(1000) == 250 && notes.Samples.Layers[notes.Lane(3)[0].Sample.Layer - 1].Volume == 50,
                    "7K, hold, BPM, short measure and volume");
                string[]? temporary = null;
                var preview = TrackFiles.OpenPreview(item, (chart, paths, _, preview, _) =>
                {
                    Check(preview && chart.Samples.Cues is [{ At: 0 }] && paths.Length == 2 && paths.All(File.Exists), "mix");
                    temporary = paths.ToArray();
                }, default);
                preview.Lease.Dispose();
                Check(temporary != null && !temporary.Any(File.Exists), "bank cleanup");
                Judge(item, notes, root.FullName);
            }
            File.WriteAllBytes(Path.ChangeExtension(path, ".wav"), [1]);
            using (var standalone = PlayFiles.Open((await ChartScanner.ScanAsync(path)).Charts.First(), default))
                Check(standalone.AudioPath.EndsWith(".wav") && !standalone.MusicRendered && standalone.SamplePaths.All(string.IsNullOrEmpty), "full mix");
            Array.Clear(bytes, 64, 8);
            Check(ChartReader.ReadPlayable(bytes, ".ojn").Lane(2)[0].StartMs == 250, "only HX");
            Reject(() => ChartReader.ReadAll(bytes.AsSpan(0, 305), ".ojn"));
            Reject(() => ChartReader.ReadPlayable(bytes, ".ojn", 0));
            Reject(() => new OjmBank(new MemoryStream(bank), bank.Length - 1, default).Read(_ => false, (_, _) => Stream.Null));
            Console.WriteLine("OJN 7K, ZIP, bank, O2Jam selection and replay passed");
        }
        finally { root.Delete(true); }
    }

    private static void Judge(IndexedChart item, PlayChart notes, string profile)
    {
        var source = JudgementSource.From(item.Metadata);
        var selection = new JudgementSelection();
        selection.Context(source, null, 120);
        Check(selection.Active.Style == JudgeStyle.O2Jam && selection.Preview.Label == "O2Jam Normal", "native default");
        var request = selection.Request;
        selection.SelectStyle(JudgeStyle.O2JamHard);
        var restored = new JudgementSelection();
        Check(restored.Load(selection.Save()) && restored.Active.Style == JudgeStyle.OsuLazer &&
            restored.Request.Resolve(source, null).Style == JudgeStyle.O2JamHard, "separate saved preset");
        var rules = request.Resolve(source, null);
        var judge = new Judgement(notes, profile: rules);
        PlayInput[] edges = [new(312.5, item.Metadata.DifficultyIndex, true), new(325, item.Metadata.DifficultyIndex, false),
            new(500, 3, true), new(1550, 3, false), new(2050, 6, true), new(2060, 6, false)];
        foreach (var edge in edges) judge.Apply(edge);
        Check(rules.O2JamGrid && judge.Result is { Perfect: 2, Great: 2, Count: 4 } && judge.O2?.Score == 600,
            "COOL boundary and hold tail uses its own position");
        var store = new ReplayStore(profile);
        string key = SongHistory.Identity(item);
        string path = store.Save(key, ChartFormat.O2Jam, 7, 0, rules, ManiaModSet.Empty, edges,
            new(judge.Score, judge.Result.MaxCombo) { O2JamScore = judge.O2?.Score });
        using var file = File.OpenRead(Path.Combine(profile, "replays", path + ".ynr"));
        var summary = ReplayReader.Decode(file, file.Name).Header.Summary;
        Check(summary?.Score == judge.Score && summary.O2JamScore == 600, "dual score summary");
        var replay = store.Open(path, key, ChartFormat.O2Jam, 7).Replay;
        var study = new ReplayStudy(notes, replay).Evaluate(replay.Profile, 0);
        Check(replay.Profile.O2JamGrid && study.Result == judge.Result && study.O2?.Score == judge.O2?.Score, "replay equality");
    }

    private static void OggSlots()
    {
        // Synthetic Ogg signatures exercise slot addressing only, without decoding music.
        foreach (bool m30 in new[] { false, true })
        {
            using var input = new MemoryStream();
            using var writer = new BinaryWriter(input);
            if (m30)
            {
                writer.Write("M30\0"u8);
                foreach (int field in new[] { 1, 0, 1, 28, 56, 0 }) writer.Write(field);
                writer.Write(new byte[32]);
                foreach (int field in new[] { 4, 0, 0, 1, 0 }) writer.Write(field);
            }
            else
            {
                writer.Write("OJM\0"u8);
                foreach (int field in new[] { 2 << 16, 20, 20, 96 }) writer.Write(field);
                writer.Write(new byte[36 + 32]); // empty M0, followed by M1
                writer.Write(4);
            }
            writer.Write("OggS"u8);
            input.Position = 0;
            using var output = new MemoryStream();
            new OjmBank(input, input.Length, default).Read(key => key == "M1", (_, ext) =>
            {
                Check(ext == ".ogg", "Ogg extension");
                return output;
            });
            Check(output.ToArray().AsSpan().SequenceEqual("OggS"u8), "Ogg reference");
        }
    }

    private static void Reject(Action run)
    {
        try { run(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Malformed O2Jam data accepted");
    }
}
