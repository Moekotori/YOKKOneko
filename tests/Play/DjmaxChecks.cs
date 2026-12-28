using System.IO.Compression;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class DjmaxChecks
{
    private static void Check(bool passed, string message)
    {
        if (!passed) throw new Exception("DJMAX " + message);
    }

    public static async Task Run()
    {
        var root = Directory.CreateTempSubdirectory("neko-djmax-");
        try
        {
            string folder = root.FullName;
            var pt = DjmaxFixture.Make(7);
            var trailer = DjmaxFixture.Make(5, respect: true, sides: true);
            foreach (var (bytes, ext) in new[] { (pt, ".pt"), (trailer, ".bytes"), (DjmaxFixture.Make(7, extended: true), ".PT") })
            {
                var chart = ChartReader.ReadPlayable(bytes, ext);
                Check(chart.Keys == 7 && chart.Count == 7 && chart.Bms == default &&
                    chart.Lane(3)[0] is { StartMs: 500, EndMs: 1250 } &&
                    chart.Lane(0)[0] is { StartMs: 1250, IsHold: false } && chart.Lane(6).Length == 1, "lanes and tempo");
                Check(chart.Timing.ScrollPosition(1000) == 1000 && chart.Timing.ScrollPosition(1250) == 1500 &&
                    chart.ScrollProfile.HasSv, ext + " tempo scroll through a hold");
                var audio = chart.Samples;
                int layer = chart.Lane(3)[0].Sample.Layer;
                Check(audio.Files[audio.Layers[layer - 1].File] == "hit.ogg" && audio.Layers[layer - 1].Volume == 50 &&
                    audio.Cues is [{ At: 250 } cue] && audio.Files[audio.Layers[cue.Layer - 1].File] == "backing.wav", "sample bank");
                FormatChecks.Replay(chart);
                Reject(bytes[..^1], ext);
                Reject(bytes[..12], ext);
            }
            var bad = (byte[])trailer.Clone();
            Array.Fill(bad, (byte)255, 8 + 2 * 67 + 70, 4);
            Reject(bad, ".bytes");
            bad = (byte[])pt.Clone();
            bad[24 + 2 * 66] = 0;
            Reject(bad, ".pt");

            File.WriteAllBytes(Path.Combine(folder, "demo_ORG_HD_7KEY.pt"), pt);
            File.WriteAllBytes(Path.Combine(folder, "demo_5kNM1.pt"), DjmaxFixture.Make(5));
            File.WriteAllText(Path.Combine(folder, "backing.ogg"), "backing");
            File.WriteAllText(Path.Combine(folder, "hit.wav"), "key");
            var scan = await ChartScanner.ScanAsync(folder);
            Check(scan.Sets is [{ Difficulties.Count: 2 }] && scan.Charts.All(c => c.FormatName == "DJMAX" &&
                c.Metadata is { Title: "demo", HoldCount: 1 } && PlayFiles.Supported(c)), "local groups");
            var five = scan.Charts.Single(c => c.Metadata.Keys == 5);
            var read = PlayFiles.ReadNotes(five, default);
            Check(read.Keys == 7 && read.Count == 5 && read.Lane(0).IsEmpty && read.Lane(6).IsEmpty, "5K center");
            using (var opened = PlayFiles.Open(five, default))
                Check(opened.SamplePaths.All(File.Exists) && File.Exists(opened.AudioPath), "loose audio resolution");

            string pack = Path.Combine(folder, "respect.zip");
            using (var zip = ZipFile.Open(pack, ZipArchiveMode.Create))
            {
                void Put(string name, byte[] data)
                {
                    using var stream = zip.CreateEntry("set/" + name).Open();
                    stream.Write(data);
                }
                foreach (int mode in new[] { 4, 5, 6, 8 })
                    Put($"deck_{mode}B_SC.BYTES", DjmaxFixture.Make(mode, respect: true, sides: true));
                Put("backing.ogg", [1]);
                Put("hit.wav", [2]);
                Put("cover.png", [3]);
            }
            var index = new SongIndex(await ChartScanner.ScanAsync(pack));
            var history = new SongHistory(folder);
            Check(index.Groups.Length == 1 && index.Charts.Length == 4 && index is { Six: 1, Seven: 1, Eight: 1, Ten: 1, Double: 0 } &&
                index.Query("format=DJMAX 6k", 0, SongShelf.All, SongOrder.Title, history).Single().Charts.Length == 1 &&
                index.QueryPacks("DJMAX", 0, PackKind.Archive) is [{ Six: 1, Seven: 1, Eight: 1, Ten: 1, Double: 0 }],
                "ZIP filtering and single-stage widths");
            foreach (var item in index.Charts)
            {
                bool mixed = false;
                using var opened = PlayFiles.Open(item, default, mix: (map, paths, _, _, _) =>
                {
                    mixed = map.Samples.Cues is [{ At: 250 }] && paths.Length == 2 && paths.All(File.Exists);
                });
                var chart = opened.Chart;
                Check(mixed && opened.MusicRendered && chart.Keys == item.Metadata.Keys && chart.Count == chart.Keys &&
                    item.Background != null && item.Metadata.Difficulty.EndsWith("SC"), "ZIP preview and play");
                FormatChecks.Replay(chart);
                var store = new ReplayStore(folder);
                string key = SongHistory.Identity(item);
                string replay = store.Save(key, ChartFormat.Djmax, chart.Keys, 0, JudgementProfile.Default,
                    ManiaModSet.Empty, ManiaBeatmapModTransformer.AutoInputs(chart));
                Check(store.Open(replay, key, ChartFormat.Djmax, chart.Keys).Replay.RequiredLanes == chart.Keys, "local replay");
            }
            string loose = Path.Combine(folder, "plain_4B_NM.bytes");
            File.WriteAllBytes(loose, DjmaxFixture.Make(4, respect: true, samples: false));
            File.WriteAllText(Path.Combine(folder, "plain.mp3"), "track");
            var plain = (await ChartScanner.ScanAsync(loose)).Charts.Single();
            using var direct = PlayFiles.Open(plain, default);
            Check(direct.Chart.Keys == 4 && direct.AudioPath.EndsWith("plain.mp3"), "independent audio");
            await CheckOldZip(root.CreateSubdirectory("migration"), trailer);
            Console.WriteLine("DJMAX binary, timing, lane, ZIP, sample and replay checks passed");
        }
        finally { root.Delete(recursive: true); }
    }

    private static async Task CheckOldZip(DirectoryInfo profile, byte[] pattern)
    {
        string songs = profile.CreateSubdirectory("songs").FullName;
        string path = Path.Combine(songs, "mixed.zip");
        var sources = LibrarySources.Read(profile.FullName).Select(songs);
        Task<MountedSongs> Open() => MountedSongs.OpenAsync(profile.FullName, sources, "");
        void Write(string extension)
        {
            using var output = File.Create(path);
            using var zip = new ZipArchive(output, ZipArchiveMode.Create);
            using (var first = zip.CreateEntry("old.bms").Open())
                first.Write("#TITLE Original\n#BPM 120\n#WAV01 demo.wav\n#00119:01\n"u8);
            using (var song = zip.CreateEntry("demo.wav").Open()) song.WriteByte(1);
            using var next = zip.CreateEntry("demo_5B_HD." + extension).Open();
            next.Write(pattern);
        }
        Write("other");
        var stamp = File.GetLastWriteTimeUtc(path);
        long size = new FileInfo(path).Length;
        using (var cold = await Open()) Check(cold.Read(null).Songs.Charts.Length == 1, "old ZIP");
        string cache = Directory.GetFiles(Path.Combine(profile.FullName, "index"), "*.ynlib").Single();
        using (var index = File.OpenWrite(cache)) { index.Position = 6; index.WriteByte(5); }
        Write("bytes");
        File.SetLastWriteTimeUtc(path, stamp);
        Check(size == new FileInfo(path).Length, "ZIP fixture size");
        using (var update = await Open())
        {
            var view = update.Read(null);
            Check(view.Songs.Charts.Length == 2 && view.Reused == 1, "refresh ZIP membership");
            var added = view.Songs.Charts.Single(c => c.Metadata.Format == ChartFormat.Djmax);
            using var files = PlayFiles.Open(added, default);
            Check(File.ReadAllBytes(files.AudioPath) is [1], "ZIP full mix fallback");
        }
        using var warm = await Open();
        Check(warm.Read(null).Reused == 2, "warm DJMAX index");
    }

    private static void Reject(byte[] data, string extension)
    {
        try { ChartReader.Read(data, extension); }
        catch (InvalidDataException) { return; }
        throw new Exception("DJMAX malformed file accepted");
    }
}
