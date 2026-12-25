using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

// Quaver.API Replay.Write, including pre-0.0.2 signed 32-bit ModIdentifier.
internal static class QuaverReplay
{
    public static PlayReplay Read(BinaryReader reader, CancellationToken token)
    {
        string version = Text(reader);
        if (version is not ("None" or "0.0.1" or "0.0.2" or "0.0.3"))
            throw new InvalidDataException("不支持此 Quaver 回放版本");
        string hash = Md5(Text(reader));
        Text(reader);
        string player = Text(reader);
        Text(reader);
        reader.ReadInt64();
        int keys = reader.ReadInt32() switch
        {
            1 => 4, 2 => 7, _ => throw new InvalidDataException("只支持 Quaver 4K / 7K 回放")
        };
        long flags = version is "None" or "0.0.1" ? reader.ReadInt32() : reader.ReadInt64();
        if (flags == -1) flags = 0;
        if (version is "None" or "0.0.1") flags = (uint)flags;
        reader.BaseStream.Position += (10 + (version == "0.0.3" ? 1 : 0) + (version == "None" ? 0 : 1)) * 4;
        bool Has(int bit) => (flags & (1L << bit)) != 0;
        if (Has(23) || Has(29) || Has(30) || Has(32) || Has(45))
            throw new InvalidDataException("此 Quaver 回放的谱面转换暂不支持");
        var mods = new List<ManiaModId>();
        if (Has(0)) mods.Add(ManiaModId.ConstantSpeed);
        if (Has(22)) mods.Add(ManiaModId.HoldOff);
        if (Has(31)) mods.Add(ManiaModId.Mirror);
        double rate = 1;
        for (int bit = 1; bit <= 42; bit++)
        {
            if (!Has(bit)) continue;
            int percent = bit switch
            {
                <= 5 => 40 + bit * 10, <= 15 => 50 + bit * 10,
                >= 24 and <= 28 => 55 + (bit - 24) * 10,
                >= 33 => 105 + (bit - 33) * 10, _ => 0
            };
            if (percent == 0) continue;
            if (rate != 1) throw new InvalidDataException("Quaver 回放变速冲突");
            rate = percent / 100d;
        }
        var stream = reader.BaseStream;
        string frames = Lzma(reader, (int)(stream.Length - stream.Position), token);
        return Frames(frames, false, hash, player, keys, JudgementProfile.Preset(JudgeStyle.Quaver),
            WithRate(mods, rate), token);
    }
}
