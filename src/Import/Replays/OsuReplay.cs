using YokkoNeko.Core;
using System.Text.Json;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

internal static class OsuReplay
{
    internal static void RequireMania(int mode)
    {
        if (mode != 3) throw new InvalidDataException("issue.osu.replay");
    }

    private static string Field(BinaryReader reader) => reader.ReadByte() switch
    {
        0 => "", 11 => Text(reader), _ => throw new InvalidDataException("issue.osu.string")
    };

    internal static (int Version, string Hash, string Player, Result Hits) ReadPrefix(BinaryReader reader)
    {
        RequireMania(reader.ReadByte());
        int version = reader.ReadInt32();
        string hash = Md5(Field(reader)), player = Field(reader);
        Field(reader); // replay hash
        int great = reader.ReadUInt16(), ok = reader.ReadUInt16(), meh = reader.ReadUInt16();
        int perfect = reader.ReadUInt16(), good = reader.ReadUInt16(), miss = reader.ReadUInt16();
        return (version, hash, player, new Result(perfect, great, good, miss, 0, 0) { Ok = ok, Meh = meh });
    }

    public static ReplayRecording Read(BinaryReader reader, CancellationToken token)
    {
        var (version, hash, player, hits) = ReadPrefix(reader);
        var summary = new ReplaySummary(reader.ReadInt32(), reader.ReadUInt16());
        reader.ReadBoolean(); // perfect
        int flags = reader.ReadInt32();
        Field(reader); // HP graph
        long ticks = reader.ReadInt64();
        long played = ticks > DateTime.UnixEpoch.Ticks && ticks <= DateTime.MaxValue.Ticks
            ? (ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerSecond : 0;
        string frames = Lzma(reader, reader.ReadInt32(), token);
        bool stable = version < 30000000;
        var mods = new List<ManiaModId>();
        int? seed = null;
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
                        if (code == "RD")
                        {
                            if (!mod.TryGetProperty("settings", out var options) ||
                                !options.TryGetProperty("seed", out var value) || !value.TryGetInt32(out int number))
                                throw new InvalidDataException("issue.osu.seed");
                            seed = number;
                        }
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
                            "MR" => ManiaModId.Mirror, "RD" => ManiaModId.Random,
                            "EZ" => ManiaModId.Easy, "HR" => ManiaModId.HardRock,
                            "HD" => ManiaModId.Hidden, "FI" => ManiaModId.FadeIn, "FL" => ManiaModId.Flashlight,
                            "DA" => ManiaModId.DifficultyAdjust, "NR" => ManiaModId.NoRelease,
                            "HO" => ManiaModId.HoldOff, "CS" => ManiaModId.ConstantSpeed,
                            "V2" => ManiaModId.ScoreV2, "NF" => ManiaModId.NoFail,
                            "CL" or "SD" or "PF" or "AT" or "CN" or "NP" or "AC" or "MU" or "CO" => null,
                            _ => throw new InvalidDataException(Issue.With("issue.osu.mod", code))
                        };
                        if (id.HasValue) mods.Add(id.Value);
                    }
                }
            }
        }
        if (!hasSettings)
        {
            bool Has(int bit) => (flags & (1 << bit)) != 0;
            if ((flags & 0x1f2f8000) != 0) throw new InvalidDataException("issue.osu.convert");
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
        var profile = JudgementProfile.Preset(mods.Contains(ManiaModId.ScoreV2) ? JudgeStyle.OsuScoreV2 :
            stable ? JudgeStyle.OsuStable : JudgeStyle.OsuLazer);
        var recorded = hits with { MaxCombo = summary.Combo, Style = profile.Style };
        summary = summary with { Accuracy = recorded.Judged > 0 ? recorded.Accuracy : -1 };
        var replay = Frames(frames, true, hash, player, null, profile,
            new(mods, randomSeed: seed, fixedRateSpeedChange: rate, fixedRateAdjustPitch: pitch,
                difficultyAdjustOverallDifficulty: od), token, played, recorded: recorded.Count == 0 ? null : recorded,
            keepSamples: version < 30000000 && profile.Style == JudgeStyle.OsuStable);
        return ReplayRecording.Direct(ReplaySource.Osu, replay, summary);
    }
}
