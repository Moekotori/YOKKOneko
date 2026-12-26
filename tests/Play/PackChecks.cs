using System.IO.Compression;
using System.Text;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

internal static class PackChecks
{
    public static async Task Run(string assets)
    {
        var root = Directory.CreateTempSubdirectory("neko-packs-");
        try
        {
            using (var archive = ZipFile.Open(Path.Combine(root.FullName, "Duet.zip"), ZipArchiveMode.Create))
            {
                Write(archive, "broken.osz", [1, 2, 3]);
                Write(archive, "../ignored.osz", [1]);
                foreach (string stem in new[] { "blue_signal", "waterfall" })
                {
                    using var member = archive.CreateEntry(stem + ".osz", CompressionLevel.NoCompression).Open();
                    using var inner = new ZipArchive(member, ZipArchiveMode.Create);
                    string original = File.ReadAllText(Path.Combine(assets, stem + "_4k.osu"));
                    string text = original.Replace(stem + ".ogg", "audio.ogg")
                        .Replace("[TimingPoints]", "[Events]\n0,0,\"image.png\",0,0\n\n[TimingPoints]");
                    Write(inner, "map.osu", Encoding.UTF8.GetBytes(text));
                    Write(inner, "audio.ogg", File.ReadAllBytes(Path.Combine(assets, stem + ".ogg")));
                    Write(inner, "image.png", File.ReadAllBytes(Path.Combine(assets, "..", "home", "avatar.png")));
                }
            }
            var scan = await ChartScanner.ScanAsync(root.FullName);
            var library = new SongIndex(scan);
            Check(scan.Issues.Count == 2 && library.Groups.Length == 2, "bad inner package isolation");
            Check(library.Packs is [{ Kind: PackKind.Archive, Name: "Duet", Four: 2, Seven: 0 }], "one ZIP of two OSZs");
            var pack = library.QueryPacks("duet waterfall", 4, PackKind.Archive).Single();
            Check(pack.Songs.Length == 1 && library.QueryPacks("", 7, PackKind.All).Length == 0, "pack + song query");
            Check((await ChartScanner.ScanAsync(root.FullName, scan)).Progress.Reused == 2, "nested index reuse");
            foreach (var chart in library.Charts)
            {
                string stem = Path.GetFileNameWithoutExtension(chart.File.Container)!;
                var track = File.ReadAllBytes(Path.Combine(assets, stem + ".ogg"));
                var details = await chart.ReadDetailsAsync();
                Check(details.Metadata.Title == (stem == "blue_signal" ? "Blue Signal" : "Waterfall"), "nested identity");
                Check(SongArtwork.Read(chart.Background!, default).Length > 0, "nested art");
                using var files = new TrackFiles();
                Check(track.SequenceEqual(File.ReadAllBytes(files.Open(chart, default))), "nested preview audio");
                using var play = PlayFiles.Open(chart, default);
                Check(play.Chart.Keys == 4 && track.SequenceEqual(File.ReadAllBytes(play.AudioPath)), "nested play audio");
            }
            await StableCollection(root, assets);
        }
        finally
        {
            foreach (var file in root.GetFiles()) file.Delete();
            root.Delete();
        }
    }

    private static async Task StableCollection(DirectoryInfo root, string assets)
    {
        foreach (string stem in new[] { "blue_signal", "waterfall" })
            foreach (string suffix in new[] { "_4k.osu", "_7k.osu", ".ogg" })
                File.Copy(Path.Combine(assets, stem + suffix), Path.Combine(root.FullName, stem + suffix));
        var scan = await ChartScanner.ScanAsync(root.FullName);
        string Hash(string file) => scan.Charts.Single(c => Path.GetFileName(c.File.Path) == file).OsuMd5!;
        var database = Path.Combine(root.FullName, "collection.db");
        using (var writer = new BinaryWriter(File.Create(database)))
        {
            writer.Write(20241201);
            writer.Write(1);
            writer.Write((byte)11);
            writer.Write("Training");
            writer.Write(4);
            foreach (string hash in new[] { Hash("waterfall_7k.osu"), Hash("blue_signal_4k.osu"),
                         Hash("waterfall_7k.osu"), new string('f', 32) })
            {
                writer.Write((byte)11);
                writer.Write(hash);
            }
        }
        var collected = await ChartScanner.ScanAsync(database);
        var library = new SongIndex(collected);
        var pack = library.QueryPacks("training", 0, PackKind.Collection).Single();
        Check(pack is { Four: 1, Seven: 1, Songs.Length: 2 }, "stable duplicate and missing entries");
        var songs = library.Query("", 0, SongShelf.Packs, SongOrder.Title, new SongHistory(root.FullName), pack: pack.Id);
        Check(songs.Select(s => library.Charts[s.Charts.Single()].Metadata.Title).SequenceEqual(["Waterfall", "Blue Signal"]),
            "stable order and exact difficulties");
        Check(library.QueryPacks("blue", 7, PackKind.Collection).Length == 0, "no uncollected sibling difficulty");
        // The first scan owns the selected rows, the second holds independent collection references.
        var merged = SongIndex.Combine([scan, collected]);
        Check(merged.Charts.Length == library.Charts.Length &&
            merged.QueryPacks("training", 0, PackKind.Collection) is [{ Four: 1, Seven: 1, Songs.Length: 2 }] &&
            merged.QueryPacks("blue", 7, PackKind.Collection).Length == 0, "overlapping collection identity");
    }

    private static void Write(ZipArchive zip, string name, byte[] data)
    {
        using var output = zip.CreateEntry(name).Open();
        output.Write(data);
    }

    private static void Check(bool valid, string test)
    {
        if (!valid) throw new InvalidOperationException(test);
    }
}
