using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

// Quaver.API Replay.Write, including pre-0.0.2 signed 32-bit ModIdentifier.
public static class QuaverReplay
{
    public static int RatePercent(int bit) => bit switch
    {
        <= 5 => 40 + bit * 10, <= 15 => 50 + bit * 10,
        >= 24 and <= 28 => 55 + (bit - 24) * 10,
        >= 33 => 105 + (bit - 33) * 10, _ => 0
    };

    internal static (string Version, string Hash, string Player, long Played, int Keys, long Flags, ReplaySummary Summary)
        ReadPrefix(BinaryReader reader)
    {
        string version = Text(reader);
        if (version is not ("None" or "0.0.1" or "0.0.2" or "0.0.3"))
            throw new InvalidDataException("issue.quaver.replay");
        string hash = Text(reader);
        if (!EtternaReplay.IsChartKey(hash)) Md5(hash);
        Text(reader);
        string player = Text(reader);
        Text(reader);
        long played = reader.ReadInt64() / 1000;
        int keys = reader.ReadInt32() switch
        {
            1 => 4, 2 => 7, _ => throw new InvalidDataException("issue.quaver.keys")
        };
        long flags = version is "None" or "0.0.1" ? reader.ReadInt32() : reader.ReadInt64();
        if (flags == -1) flags = 0;
        if (version is "None" or "0.0.1") flags = (uint)flags;
        int score = reader.ReadInt32();
        float percent = reader.ReadSingle();
        var summary = new ReplaySummary(score, reader.ReadInt32())
            { Accuracy = percent is >= 0 and <= 100 ? percent / 100d : -1 };
        return (version, hash, player, played, keys, flags, summary);
    }

    internal static ReplayRecording Read(BinaryReader reader, CancellationToken token)
    {
        var (version, hash, player, played, keys, flags, summary) = ReadPrefix(reader);
        reader.BaseStream.Position += (version == "0.0.3" ? 8 : 7) * sizeof(int);
        int seed = version == "None" ? -1 : reader.ReadInt32();
        bool Has(int bit) => (flags & (1L << bit)) != 0;
        if (Has(29) || Has(30) || Has(32))
            throw new InvalidDataException("issue.quaver.convert");
        var mods = new List<ManiaModId>();
        if (Has(0)) mods.Add(ManiaModId.ConstantSpeed);
        if (Has(21)) mods.Add(ManiaModId.NoFail);
        if (Has(22)) mods.Add(ManiaModId.HoldOff);
        if (Has(31)) mods.Add(ManiaModId.Mirror);
        int[]? lanes = null;
        if (Has(23))
        {
            if (seed == -1) throw new InvalidDataException("issue.quaver.seed");
            mods.Add(ManiaModId.Random);
            lanes = Enumerable.Range(0, keys).ToArray();
            var random = new Random(seed);
            for (int i = keys - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (lanes[i], lanes[j]) = (lanes[j], lanes[i]);
            }
            // Quaver applies Mirror before its seeded shuffle.
            if (Has(31)) Array.Reverse(lanes);
        }
        double rate = 1;
        for (int bit = 1; bit <= 42; bit++)
        {
            if (!Has(bit)) continue;
            int percent = RatePercent(bit);
            if (percent == 0) continue;
            if (rate != 1) throw new InvalidDataException("issue.quaver.speed");
            rate = percent / 100d;
        }
        var stream = reader.BaseStream;
        string frames = Lzma(reader, (int)(stream.Length - stream.Position), token);
        var profile = JudgementProfile.Preset(JudgeStyle.Quaver) with { MinesEnabled = !Has(45) };
        var replay = Frames(frames, false, hash, player, keys, profile, WithRate(mods, rate, seed), token, played, lanes);
        return ReplayRecording.Direct(ReplaySource.Quaver, replay, summary);
    }
}
