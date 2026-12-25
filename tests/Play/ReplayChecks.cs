using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SharpCompress.Compressors.LZMA;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

internal static class ReplayChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Replay: " + message);
    }

    private static byte[] Compress(string text)
    {
        using var data = new MemoryStream();
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        using (var encoder = LzmaStream.Create(new LzmaEncoderProperties(false, 1 << 16, 64), false, data))
        {
            data.Write(encoder.Properties);
            data.Write(BitConverter.GetBytes((long)bytes.Length));
            encoder.Write(bytes);
        }
        return data.ToArray();
    }

    private static byte[] Osr(string hash, bool lazer)
    {
        using var data = new MemoryStream();
        using var w = new BinaryWriter(data);
        w.Write((byte)3);
        w.Write(lazer ? 30000019 : 20240901);
        w.Write((byte)11);
        w.Write(hash);
        w.Write((byte)11);
        w.Write("Tester");
        w.Write((byte)0);
        w.Write(new byte[19]);
        w.Write(lazer ? 64 : 0);
        w.Write((byte)0);
        w.Write(0L);
        var frames = Compress("0|256|-500|0,-1|256|-500|0,101|1|0|0,0|3|0|0,25|1|0|0,575|0|0|0,-12345|0|0|42,");
        w.Write(frames.Length);
        w.Write(frames);
        w.Write(0L);
        if (lazer)
        {
            var settings = Compress("""{"mods":[{"acronym":"DT","settings":{"speed_change":1.25}}]}""");
            w.Write(settings.Length);
            w.Write(settings);
        }
        return data.ToArray();
    }

    private static byte[] Qr(string hash)
    {
        using var data = new MemoryStream();
        using var w = new BinaryWriter(data);
        foreach (var value in new[] { "0.0.3", hash, "", "QA", "12/01/2026" }) w.Write(value);
        w.Write(0L);
        w.Write(2);
        w.Write((1L << 31) | (1L << 35));
        w.Write(new byte[48]);
        w.Write(Compress("-10000|0,100|64,110|64,700|0,"));
        return data.ToArray();
    }

    private static byte[] Mr(string hash)
    {
        using var data = new MemoryStream();
        using var w = new BinaryWriter(data);
        void Text(string text) { w.Write(text.Length); w.Write(Encoding.ASCII.GetBytes(text)); }
        Text("mr format head");
        w.Write(1);
        Text(hash);
        Text("4K");
        Text("demo");
        Text("artist");
        w.Write(new byte[28]);
        w.Write(16);
        w.Write(3);
        Text("mr data");
        w.Write(1);
        w.Write(4);
        w.Write(new byte[9]);
        foreach (var (at, action) in new[] { (100, 1), (200, 1), (200, 2), (300, 2) })
        {
            w.Write(at);
            w.Write((byte)action);
            w.Write((byte)0);
        }
        return data.ToArray();
    }

    public static async Task Run(string[] samples)
    {
        string folder = Directory.CreateTempSubdirectory("replay-").FullName;
        try
        {
            string FileAt(string name) => Path.Combine(folder, name);
            File.WriteAllBytes(FileAt("a.ogg"), [0]);
            File.WriteAllText(FileAt("a.qua"), "Mode: Keys7\nAudioFile: a.ogg\nHitObjects:\n- StartTime: 100\n  Lane: 1\n  EndTime: 700\n");
            File.WriteAllText(FileAt("a.mc"), """
                {"meta":{"mode":0,"mode_ext":{"column":4},"song":{"title":"Demo"}},
                "time":[{"beat":[0,0,1],"bpm":120}],"note":[{"beat":[0,0,1],"sound":"a.ogg","type":1},
                {"beat":[0,1,5],"column":0},{"beat":[0,2,5],"column":0}]}
                """);
            File.WriteAllText(FileAt("a.sm"), """
                #TITLE:Demo;#MUSIC:a.ogg;#OFFSET:-0.1;#BPMS:0=120;
                #NOTES:dance-single::Hard:5::0100;
                #NOTES:dance-single::Easy:2::1000;
                """);
            File.WriteAllText(FileAt("a.osu"), """
                osu file format v14
                [General]
                AudioFilename: a.ogg
                Mode: 3
                [Difficulty]
                CircleSize:4
                OverallDifficulty:6
                [HitObjects]
                64,192,100,128,0,700:0:0:0:0:
                192,192,100,1,0,0:0:0:0:
                """);
            var scan = await ChartScanner.ScanAsync(folder);
            var charts = scan.Charts.Where(PlayFiles.Supported).ToArray();
            Check(charts.Length == 5, "fixture chart count " + charts.Length + " " + string.Join(", ", scan.Issues));
            string Md5(string name) => Convert.ToHexString(MD5.HashData(File.ReadAllBytes(FileAt(name)))).ToLowerInvariant();
            PlayReplay Open(string name, byte[] data)
            {
                File.WriteAllBytes(FileAt(name), data);
                return ReplayFiles.Open(FileAt(name), charts, 0, default).Replay;
            }
            var stable = Open("test.OSR", Osr(Md5("a.osu"), false));
            var lazer = Open("lazer.osr", Osr(Md5("a.osu"), true));
            Check(stable.Profile.Style == JudgeStyle.OsuStable && stable.Inputs.Length == 4 &&
                stable.Inputs[0] == new PlayInput(100, 0, true) && stable.Inputs[3] == new PlayInput(700, 0, false),
                "stable intro, seed and key mask");
            Check(lazer.Profile.Style == JudgeStyle.OsuLazer && lazer.Mods.PlaybackRate == 1.25, "lazer settings");
            var quaver = Open("test.qr", Qr(Md5("a.qua")));
            Check(quaver.Profile.Style == JudgeStyle.Quaver && quaver.Mods.Contains(ManiaModId.Mirror) &&
                quaver.Mods.PlaybackRate == 1.25 && quaver.Inputs.Length == 2 && quaver.Inputs[1].TimeMs == 700, "Quaver");
            var malody = Open("test.mr", Mr(Md5("a.mc")));
            Check(malody.Profile == new JudgementProfile(JudgeStyle.MalodyPc, 3) && malody.Mods.PlaybackRate == 1.2 &&
                !malody.Inputs[1].Down && malody.Inputs[2].Down, "Malody judge, speed and re-press");
            string key = "X" + Convert.ToHexString(SHA1.HashData("1000120"u8));
            string score = "S" + new string('b', 40);
            using (var gz = new GZipStream(File.Create(FileAt(score + "z")), CompressionMode.Compress))
                gz.Write(Encoding.UTF8.GetBytes($"{key} {score} 1.0 -0.1 0.0 nomods 0 3\n0 1 0.1 0 0 1 0\n0 0 0.2 -1 0 0 0\nX 1 48 1 0\n"));
            var (index, etterna) = ReplayFiles.Open(FileAt(score + "z"), charts, 0, default);
            Check(charts[index].Metadata.DifficultyIndex == 1 && etterna.Profile == new JudgementProfile(JudgeStyle.Etterna, 4)
                && etterna.Inputs[0].TimeMs == 0, "Etterna beat-zero origin and difficulty");
            foreach (var (name, data) in new[] { ("bad.osr", Osr(new string('0', 32), false)), ("bad.mr", Mr(Md5("a.mc"))[..^2]),
                ("bad.qr", Qr(Md5("a.qua"))[..30]), ("wrong.osr", new byte[] { 0 }) })
            {
                try { Open(name, data); throw new Exception("unexpected replay " + name); }
                catch (InvalidDataException) { }
            }

            await using var audio = new AudioSession(new Clock());
            var early = YokkoNeko.Import.ChartReader.ReadMania(Encoding.UTF8.GetBytes(
                File.ReadAllText(FileAt("a.osu")).Replace("v14", "v4")));
            var earlyPlay = new PlaySession(early, audio, new("demo", 0, "", 48000, 0), replay: stable);
            await earlyPlay.StartAsync(false, default);
            earlyPlay.Tick(1610, 1000);
            Check(!earlyPlay.IsDown(0), "legacy chart input must follow the 24ms chart offset");
            earlyPlay.Tick(2500, 1000);
            Check(earlyPlay.Judge.Result.Perfect == 2, "legacy timing on head and tail");
            await earlyPlay.StopAsync();
            foreach (var replay in new[] { stable, lazer, quaver, malody, etterna })
            {
                var selected = PlayFiles.ReadNotes(charts.Single(c => replay.ChartKey.Equals(
                    c.OsuMd5 ?? c.Metadata.ReplayKey, StringComparison.OrdinalIgnoreCase)), default);
                var play = new PlaySession(selected, audio, new("demo", 0, "", 48000, 0),
                    new([ManiaModId.Autoplay]), new(JudgeStyle.Bms7, 2), replay);
                await play.StartAsync(false, default);
                Check(play.Judge.Rules.Style == replay.Profile.Style && play.HasRecordedInput, "override manual mode");
                int lane = replay == quaver ? 6 : 0;
                play.Tick(5000, 1000, lane, false);
                Check(play.PositionMs < 0, "ignore live input");
                play.Tick(1650, 1000);
                Check(play.IsDown(lane), "held before pause");
                await play.StopAsync();
                await play.StartAsync(true, default);
                play.Tick(1000, 1000);
                Check(play.IsDown(lane), "resume during hold");
                play.Tick(4000, 1000);
                var result = play.Judge.Result;
                Check(play.Finished && result.Perfect == play.Judge.Total && !play.IsDown(lane), "complete replay " + replay.Profile);
                await play.StartAsync(false, default);
                play.Tick(5000, 1000);
                Check(play.Judge.Result == result, "retry across a long frame");
                await play.StopAsync();
            }
        }
        finally { Directory.Delete(folder, true); }
        foreach (var path in samples)
        {
            using var stream = File.OpenRead(path);
            var replay = ReplayReader.Read(stream, path);
            Console.WriteLine($"{replay.Profile.Label()} {replay.Inputs.Length} events");
        }
        Console.WriteLine("Replay checks passed");
    }
}
