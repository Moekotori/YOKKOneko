using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library;
using YokkoNeko.Library.Replays;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

internal static class ReplayTransferChecks
{
    public static void Run()
    {
        var root = Directory.CreateTempSubdirectory("neko-transfer-");
        try
        {
            var store = new ReplayStore(root.FullName);
            var archive = new ArchiveTransfer(root.FullName);
            var mods = new ModSelection();
            mods.SetExactRate(1.237);
            PlayInput[] edges = [new(122.75, 0, true), new(132.25, 0, false)];
            var id = store.Save("key", ChartFormat.OsuMania, 4, 5, JudgementProfile.Default, mods.Active,
                edges, stoppedAtMs: 136.875);
            var destination = Path.Combine(root.FullName, "out");
            string path = store.Export(id, destination);
            if (path == store.Export(id, destination)) throw new Exception("overwritten");
            using var source = File.OpenRead(path);
            var trace = NekoReplay.Read(source);
            var copy = new ModSelection();
            var preset = ModSelection.Preset(ManiaModConfigurationCodec.Capture(trace.Mods));
            if (trace.StoppedAtMs != 136.875 || !trace.Inputs.SequenceEqual(edges) ||
                !copy.ApplyPreset(preset) || copy.Current.Fingerprint != mods.Current.Fingerprint)
                throw new Exception("transfer changed the recording");
            string file = Path.Combine(root.CreateSubdirectory("imported-replays").FullName, new string('a', 64) + ".ynr");
            File.Copy(path, file);
            if (!archive.Read(file).Header.Failed || !File.Exists(archive.Export(file, destination)))
                throw new Exception("archive transfer");
            try { archive.Read(path); throw new Exception("foreign path accepted"); }
            catch (InvalidDataException) { }
            ConvertFormats(root, store, archive, destination);
            NativeFormats(root, store, destination);
            EtternaMarkerChecks.Run(root, store, destination);
            Console.WriteLine("Replay export, conversion, failed take, archive boundary and exact rate passed");
        }
        finally { root.Delete(true); }
    }

    private static void ConvertFormats(DirectoryInfo root, ReplayStore store, ArchiveTransfer archive, string destination)
    {
        File.WriteAllText(Path.Combine(root.FullName, "chart.osu"), """
            osu file format v4
            [General]
            Mode: 3
            [Difficulty]
            CircleSize:4
            OverallDifficulty:6
            [HitObjects]
            64,192,100,1,0,0:0:0:0:
            192,192,100,1,0,0:0:0:0:
            """);
        var entry = ChartScanner.ScanAsync(root.FullName).GetAwaiter().GetResult().Charts.Single();
        string key = SongHistory.Identity(entry);
        var mods = new ManiaModSet([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.25);
        PlayInput[] edges = [new(124.25, 0, true), new(124.25, 1, true), new(182.75, 1, false), new(183, 0, false)];
        string Save(double? stop = null) => store.Save(key, ChartFormat.OsuMania, 4, 8,
            JudgementProfile.Preset(JudgeStyle.OsuLazer), mods, edges, new(98765, 2), 1735689600, stop);
        string id = Save();
        var original = store.Export(id, destination);
        var ynr = store.Export(id, destination, "ynr", entry);
        if (!File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(ynr))) throw new Exception("YNR copy");
        foreach (string format in new[] { "osr", "qr" })
        {
            string path = store.Export(id, destination, format, entry);
            var converted = ReplayFiles.Open(path, [entry], 0, default).Replay;
            int shift = format == "osr" ? 24 : 0;
            var expected = edges.Select(e => e with { TimeMs = Math.Round(e.TimeMs) - shift }).ToArray();
            if (!path.EndsWith("." + format) || !converted.Inputs.SequenceEqual(expected) ||
                converted.Mods.PlaybackRate != 1.25 || converted.PlayedAt != 1735689600 ||
                format == "osr" && converted.RecordedResult?.Perfect != 2)
                throw new Exception("incorrect conversion to " + format);
            string file = Path.Combine(root.FullName, "imported-replays", new string('b', 64) + "." + format);
            File.Copy(path, file);
            string back = archive.Export(file, destination, "ynr", entry);
            var restored = ReplayFiles.Open(back, [entry], 0, default).Replay;
            if (!restored.Inputs.SequenceEqual(edges.Select(e => e with { TimeMs = Math.Round(e.TimeMs) }).ToArray())
                || restored.Mods.PlaybackRate != 1.25 || restored.ChartKey != key)
                throw new Exception("converted YNR lost timestamp or identity");
        }
        int before = Directory.GetFiles(destination).Length;
        try { store.Export(Save(183), destination, "osr", entry); throw new Exception("lost failure"); }
        catch (InvalidDataException e) when (e.Message == "issue.export.incomplete") { }
        if (Directory.GetFiles(destination).Length != before) throw new Exception("partial conversion left behind");
    }

    private static void NativeFormats(DirectoryInfo root, ReplayStore store, string destination)
    {
        var charts = root.CreateSubdirectory("native").FullName;
        File.WriteAllBytes(Path.Combine(charts, "a.ogg"), [0]);
        File.WriteAllText(Path.Combine(charts, "a.mc"), """
            {"meta":{"mode":0,"mode_ext":{"column":4},"song":{"title":"测试曲","artist":"作曲"}},
             "time":[{"beat":[0,0,1],"bpm":120}],"note":[{"beat":[0,0,1],"sound":"a.ogg","type":1},
             {"beat":[0,1,5],"column":0},{"beat":[0,2,5],"column":0}]}
            """);
        File.WriteAllText(Path.Combine(charts, "a.sm"), """
            #TITLE:Demo;#MUSIC:a.ogg;#OFFSET:-0.1;#BPMS:0=120;
            #NOTES:dance-single::Hard:5::0100;
            #NOTES:dance-single::Easy:2::1000
            0000
            0000
            1000;
            """);
        var entries = ChartScanner.ScanAsync(charts).GetAwaiter().GetResult().Charts.ToArray();
        var mc = entries.Single(c => c.Metadata.Format == ChartFormat.Malody);
        var sm = entries.Single(c => c.Metadata.DifficultyIndex == 1);
        var mods = new ManiaModSet([ManiaModId.DoubleTime, ManiaModId.Mirror], fixedRateSpeedChange: 1.2);
        PlayInput[] inputs = [new(100.25, 3, true), new(200, 3, false), new(200, 3, true), new(258, 3, false)];
        string Save(IndexedChart entry, ManiaModSet active) => store.Save(SongHistory.Identity(entry),
            entry.Metadata.Format, 4, 0, new(JudgeStyle.MalodyPc, 3), active, inputs, new(123456, 2), 1735689600);
        var malody = Save(mc, mods);
        string mr = store.Export(malody, destination, "mr", mc);
        using (var file = File.OpenRead(mr))
        {
            var record = ReplayReader.Decode(file, mr);
            var replay = record.Bind(mc.Metadata);
            if (!mr.EndsWith(".mr") || record.Header.Summary is not { Score: 123456, Combo: 2, Title: "测试曲" } ||
                replay.Profile != new JudgementProfile(JudgeStyle.MalodyPc, 3) || replay.PlayedAt != 1735689600 ||
                replay.Mods.PlaybackRate != 1.2 || !replay.Mods.Contains(ManiaModId.Mirror) ||
                !replay.Inputs.SequenceEqual(inputs.Select(i => i with { TimeMs = Math.Round(i.TimeMs) }).ToArray()) ||
                entries[ReplayFiles.Open(mr, entries, 0, default).Index] != mc)
                throw new Exception("Malody Key header, matching or re-press");
        }
        string path = store.Export(Save(sm, mods), destination, "ettr", sm);
        string name = Path.GetFileName(path);
        var (index, take) = ReplayFiles.Open(path, entries, 0, default);
        if (entries[index] != sm || name.Length != 42 || name[0] != 'S' || name[^1] != 'z' ||
            take.Mods.PlaybackRate != 1.2 || !take.Mods.Contains(ManiaModId.Mirror) ||
            take.Inputs.Length != inputs.Length || Math.Abs(take.Inputs[0].TimeMs - .25) > .00001)
            throw new Exception("Etterna InputData identity, beat zero or timing");
        string stored = Path.Combine(root.FullName, "imported-replays", new string('c', 64) + ".ettr");
        File.Copy(path, stored);
        var copy = new ArchiveTransfer(root.FullName).Export(stored, destination, "ettr");
        if (copy == path || Path.GetFileName(copy) != name || !File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(path)))
            throw new Exception("Etterna archive lost the native name or overwrote the first export");
        using var gzip = new System.IO.Compression.GZipStream(File.OpenRead(path), System.IO.Compression.CompressionMode.Decompress);
        using var data = new StreamReader(gzip);
        if (data.ReadLine() != $"{sm.Metadata.ReplayKey} {name[..^1]} 1.2 -0.1 0 Mirror 0 3" ||
            !data.ReadLine()!.StartsWith("3 1 0.10025 0 ") || !data.ReadToEnd().Contains("X 3 144 1 0"))
            throw new Exception("Etterna score key, note row or miss");
        int before = Directory.GetFiles(destination).Length;
        try { store.Export(malody, destination, "ettr", mc); throw new Exception("wrong simfile accepted"); }
        catch (InvalidDataException e) when (e.Message == "issue.export.etterna") { }
        try { store.Export(Save(sm, mods), destination, "mr", sm); throw new Exception("wrong MC accepted"); }
        catch (InvalidDataException e) when (e.Message == "issue.export.malody") { }
        try
        {
            store.Export(Save(mc, new([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.25)), destination, "mr", mc);
            throw new Exception("invalid Malody rate accepted");
        }
        catch (InvalidDataException e) when (e.Message == "issue.export.mods") { }
        if (Directory.GetFiles(destination).Length != before) throw new Exception("incompatible file left behind");
    }
}
