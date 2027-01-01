using System.IO.Compression;
using System.Text;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;
using YokkoNeko.Library;

internal static class BmsLegacyChecks
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("BMS legacy " + detail);
    }

    public static async Task Run()
    {
        BranchesAndStops();
        Check(ChartReader.Read("#RANK 1\n#DEFEXRANK 101.25\n#00011:01"u8, ".bms") is
            { BmsRank: 2, BmsDifficulty: { Rank: 101.25, RankIsPercent: true } }, "extended NORMAL rank");
        Check(ChartReader.Read("#DEFEXRANK 50\n#RANK 4\n#00011:01"u8, ".bms") is
            { BmsRank: 4, BmsDifficulty: { Rank: 4, RankIsPercent: false } }, "last rank wins");
        await JapanesePackage();
        Console.WriteLine("PASS: BMS branches, millisecond stops, extended rank and CP932 ZIP paths");
    }

    private static void BranchesAndStops()
    {
        ReadOnlySpan<byte> map = """
            #BPM 120
            #SETSWITCH 2
            #CASE 1
            #00021:01
            #SKIP
            #CASE 2
            #BMP01　one.png
            #00004:0001
            #STP 000.500　300
            #CASE 3
            #STP 000.500 200
            #SWITCH 9
            #CASE 1
            #RANDOM 2
            #IF 1
            #BMP02 two.png
            #ELSE
            #BMP02 wrong.png
            #ENDIF
            #ENDRANDOM
            #ENDSW
            #SKIP
            #DEF
            #BMP02 wrong.png
            #STP 000 5000
            #ENDSW
            #00011:0001
            #00111:01
            #00104:02
            """u8;
        var summary = ChartReader.Read(map, ".bms");
        var chart = ChartReader.ReadPlayable(map, ".bms");
        var player = new StoryboardPlayer(chart.Storyboard!);
        Check(summary is { Keys: 4, NoteCount: 2, EndTimeMs: 2500 } && chart.EndMs == 2500 &&
            chart.Lane(0)[0].StartMs == 1000 && player.Board.Images is ["one.png", "two.png"] &&
            player.DrawBga(1000) is [{ Image: 0 }] && player.DrawBga(2499) is [{ Image: 0 }] &&
            player.DrawBga(2500) is [{ Image: 1 }], "nested choices, fallthrough and stacked millisecond stops");
    }

    private static async Task JapanesePackage()
    {
        var folder = Directory.CreateTempSubdirectory("neko-bga-jp-");
        try
        {
            var encoding = CodePagesEncodingProvider.Instance.GetEncoding(932)!;
            string path = Path.Combine(folder.FullName, "old.zip");
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create, encoding))
            {
                using (var sheet = archive.CreateEntry("作品/譜面.bms").Open())
                    sheet.Write(encoding.GetBytes("#TITLE 春\n#WAV01 音.wav\n#BMP01 背景.mpg\n#00004:01\n#00011:01"));
                using (var sound = archive.CreateEntry("作品/音.wav").Open()) sound.WriteByte(1);
                using (var movie = archive.CreateEntry("作品/背景.mpg").Open()) movie.WriteByte(2);
            }
            string outer = Path.Combine(folder.FullName, "pack.zip");
            using (var archive = ZipFile.Open(outer, ZipArchiveMode.Create))
                archive.CreateEntryFromFile(path, "nested.zip");
            foreach (string file in new[] { path, outer })
            {
                var item = (await ChartScanner.ScanAsync(file)).Charts.Single();
                using var play = PlayFiles.Open(item, default);
                Check(item.File.Entry == "作品/譜面.bms" && item.Metadata.Title == "春" &&
                    File.Exists(play.SamplePaths.Single()) && File.Exists(play.VideoPath),
                    "CP932 paths match chart, sound and video on scan and reopen");
            }
        }
        finally { folder.Delete(recursive: true); }
    }
}
