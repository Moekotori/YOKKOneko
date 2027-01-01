using System.IO.Compression;
using System.Text.Json;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;

internal static class BeatorajaReplayChecks
{
    private static byte[] Gzip(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zip = new GZipStream(output, CompressionMode.Compress)) zip.Write(data);
        return output.ToArray();
    }

    public static async Task Run(string root)
    {
        string folder = Directory.CreateDirectory(Path.Combine(root, "bms")).FullName;
        string path = Path.Combine(folder, "record.brd");
        const string notes = "#TITLE Example\n#BPM 120\n#RANK 1\n#WAV01 quiet.wav\n#00011:01\n#00016:0001\n#00019:00000100\n";
        File.WriteAllBytes(Path.Combine(folder, "quiet.wav"), [0]);
        File.WriteAllText(Path.Combine(folder, "single.bme"), notes);
        File.WriteAllText(Path.Combine(folder, "double.bme"), "#PLAYER 3\n" + notes + "#00029:01\n#00026:0001\n");
        var charts = (await ChartScanner.ScanAsync(folder)).Charts.Where(PlayFiles.Supported).ToArray();
        PlayReplay Open(object record)
        {
            File.WriteAllBytes(path, Gzip(JsonSerializer.SerializeToUtf8Bytes(record)));
            return ReplayFiles.Open(path, charts, -1, default).Replay;
        }
        string hash = charts.Single(c => c.Metadata.Keys == 7).Sha256!;
        using var packed = new MemoryStream();
        using var writer = new BinaryWriter(packed);
        foreach (var (key, micros) in new[] { (1, 123456L), (-1, 180000L), (8, 200000L), (9, 230000L),
                     (-8, 250000L), (-9, 280000L) })
        {
            writer.Write((sbyte)key);
            writer.Write(micros);
        }
        var keyinput = Convert.ToBase64String(Gzip(packed.ToArray())).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var sp = Open(new { sha256 = hash.ToLowerInvariant(), player = "QA", keyinput, date = 1700000000, randomoption = 1 });
        if (sp.Keys != 8 || sp.PlayedAt != 1700000000 || sp.Profile != new JudgementProfile(JudgeStyle.Bms7, 1) ||
            !sp.Mods.Contains(ManiaModId.Mirror) || !sp.Inputs.SequenceEqual(new PlayInput[]
            {
                new(123.456, 1, true), new(180, 1, false), new(200, 0, true),
                new(230, 0, false), new(230, 0, true), new(280, 0, false)
            }))
            throw new Exception("beatoraja packed input, timestamp, mirror or turntable overlap");

        string dpHash = charts.Single(c => c.Metadata.Keys == 14).Sha256!;
        var dp = Open(new
        {
            sha256 = dpHash,
            keylog = new object[] { new { keycode = 9, pressed = true, time = 120 },
                new { keycode = 9, time = 155 }, new { keycode = 17, pressed = true, presstime = 180050L },
                new { keycode = 17, time = 250 } }
        });
        if (dp.Keys != 16 || dp.Inputs[0] != new PlayInput(120, 8, true) ||
            dp.Inputs[2] != new PlayInput(180.05, 15, true) || dp.Inputs[3].Down)
            throw new Exception("beatoraja legacy double keylog");
        var shuffled = Open(new { sha256 = dpHash, keyinput, randomoption = 1, randomoption2 = 2,
            laneShufflePattern = new int[]?[] { null, [10, 8, 9, 11, 12, 13, 14, 15] } });
        if (!shuffled.LaneMap.SequenceEqual([0, 7, 6, 5, 4, 3, 2, 1, 9, 10, 8, 11, 12, 13, 14, 15]))
            throw new Exception("beatoraja separate mirror and random with fixed turntables");
        foreach (object invalid in new object[] { new { sha256 = hash, randomoption = 2, keyinput },
                     new { sha256 = hash, keyinput, randomoption = 2, laneShufflePattern = new int[][] { [1, 1, 2, 3, 4, 5, 6, 7] } },
                     new { sha256 = hash, keyinput = Convert.ToBase64String(Gzip([1, 2])) }, new[] { new { sha256 = hash } } })
        {
            try { Open(invalid); throw new Exception("Invalid beatoraja replay accepted"); }
            catch (InvalidDataException) { }
        }
        Console.WriteLine("beatoraja packed, legacy, SP/DP and scratch replay checks passed");
    }
}
