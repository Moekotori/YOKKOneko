using System.Text.Json;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

internal static class OsuReplay
{
    public static PlayReplay Read(BinaryReader reader, CancellationToken token)
    {
        string Field() => reader.ReadByte() switch
        {
            0 => "", 11 => Text(reader), _ => throw new InvalidDataException("osu! 回放字符串无效")
        };
        if (reader.ReadByte() != 3) throw new InvalidDataException("仅支持 osu!mania 回放");
        int version = reader.ReadInt32();
        string hash = Md5(Field()), player = Field();
        Field(); // replay hash
        reader.BaseStream.Position += 19; // six hit counts, score, combo, perfect
        int flags = reader.ReadInt32();
        Field(); // HP graph
        reader.ReadInt64();
        string frames = Lzma(reader, reader.ReadInt32(), token);
        bool stable = version < 30000000;
        var mods = new List<ManiaModId>();
        double? rate = null, od = null;
        bool pitch = false;
        bool hasSettings = false;
        if (version >= 30000001 && reader.BaseStream.Position < reader.BaseStream.Length)
        {
            reader.ReadInt64(); // legacy score ID
            int size = reader.ReadInt32();
            if (size > 0)
            {
                using var info = JsonDocument.Parse(Lzma(reader, size, token, 2 * 1024 * 1024));
                if (info.RootElement.TryGetProperty("mods", out var list))
                {
                    hasSettings = true;
                    foreach (var mod in list.EnumerateArray())
                    {
                        string? code = mod.GetProperty("acronym").GetString();
                        if (code == "CL") stable = true;
                        if (code is "DT" or "HT" or "DC" or "NC" or "DA" &&
                            mod.TryGetProperty("settings", out var settings) && settings.ValueKind == JsonValueKind.Object)
                        {
                            if (settings.TryGetProperty("speed_change", out var speed)) rate = speed.GetDouble();
                            if (settings.TryGetProperty("adjust_pitch", out var adjust)) pitch = adjust.GetBoolean();
                            if (settings.TryGetProperty("overall_difficulty", out var overall)) od = overall.GetDouble();
                        }
                        ManiaModId? id = code switch
                        {
                            "DT" => ManiaModId.DoubleTime, "NC" => ManiaModId.Nightcore,
                            "HT" => ManiaModId.HalfTime, "DC" => ManiaModId.Daycore,
                            "MR" => ManiaModId.Mirror, "EZ" => ManiaModId.Easy, "HR" => ManiaModId.HardRock,
                            "HD" => ManiaModId.Hidden, "FI" => ManiaModId.FadeIn, "FL" => ManiaModId.Flashlight,
                            "DA" => ManiaModId.DifficultyAdjust, "NR" => ManiaModId.NoRelease,
                            "HO" => ManiaModId.HoldOff, "CS" => ManiaModId.ConstantSpeed,
                            "V2" => ManiaModId.ScoreV2, "NF" => ManiaModId.NoFail,
                            "CL" or "SD" or "PF" or "AT" or "CN" or "NP" or "AC" or "MU" or "CO" => null,
                            _ => throw new InvalidDataException($"不支持此 osu! 回放 Mod ({code})")
                        };
                        if (id.HasValue) mods.Add(id.Value);
                    }
                }
            }
        }
        if (!hasSettings)
        {
            bool Has(int bit) => (flags & (1 << bit)) != 0;
            if ((flags & 0x1f2f8000) != 0) throw new InvalidDataException("暂不支持随机、双打或转键回放");
            if (Has(9)) mods.Add(ManiaModId.Nightcore);
            else if (Has(6)) mods.Add(ManiaModId.DoubleTime);
            if (Has(8)) mods.Add(ManiaModId.HalfTime);
            if (Has(0)) mods.Add(ManiaModId.NoFail);
            if (Has(1)) mods.Add(ManiaModId.Easy);
            if (Has(3)) mods.Add(ManiaModId.Hidden);
            if (Has(4)) mods.Add(ManiaModId.HardRock);
            if (Has(10)) mods.Add(ManiaModId.Flashlight);
            if (Has(20)) mods.Add(ManiaModId.FadeIn);
            if (Has(29)) mods.Add(ManiaModId.ScoreV2);
            if (Has(30)) mods.Add(ManiaModId.Mirror);
        }
        var profile = JudgementProfile.Preset(stable ? JudgeStyle.OsuStable : JudgeStyle.OsuLazer);
        return Frames(frames, true, hash, player, null, profile,
            new(mods, fixedRateSpeedChange: rate, fixedRateAdjustPitch: pitch,
                difficultyAdjustOverallDifficulty: od), token);
    }
}
