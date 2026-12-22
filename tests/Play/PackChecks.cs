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
        }
        finally
        {
            foreach (var file in root.GetFiles()) file.Delete();
            root.Delete();
        }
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
