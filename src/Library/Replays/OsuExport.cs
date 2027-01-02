using System.Text.Json;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;

namespace YokkoNeko.Library.Replays;

internal static class OsuExport
{
    public static void Write(BinaryWriter writer, string hash, PlayReplay replay, ReplaySummary summary,
        Result hits, double offset)
    {
        var mods = replay.Mods;
        int flags = 0;
        bool classic = replay.Profile.Style == JudgeStyle.OsuStable;
        bool legacy = classic || replay.Profile.Style == JudgeStyle.OsuScoreV2;
        var entries = new List<object>();
        foreach (var mod in mods.Mods)
        {
            string acronym = mod == ManiaModId.ScoreV2 ? "V2" : OsuManiaModParityCatalog.Get(mod).Acronym;
            int flag = acronym switch
            {
                "NF" => 1, "EZ" => 2, "HD" => 8, "HR" => 16, "SD" => 32, "DT" => 64,
                "HT" => 256, "NC" => 576, "FL" => 1024, "PF" => 16416, "FI" => 1 << 20,
                "V2" => 1 << 29, "MR" => 1 << 30,
                "DA" or "RD" or "DC" or "NR" or "HO" or "CS" or "CL" => 0,
                _ => throw new InvalidDataException("issue.export.mods")
            };
            flags |= flag;
            if (flag == 0 && acronym != "CL") legacy = false;
            if (mod == mods.FixedRateMod)
            {
                legacy &= mods.PlaybackRate == (acronym == "HT" ? .75 : 1.5) && !mods.FixedRateAdjustPitch;
                entries.Add(new { acronym, settings = new { speed_change = mods.PlaybackRate, adjust_pitch = mods.FixedRateAdjustPitch } });
            }
            else if (acronym == "RD")
                entries.Add(new { acronym, settings = new { seed = mods.RandomSeed } });
            else if (acronym == "DA")
            {
                var settings = new Dictionary<string, double>();
                if (mods.DifficultyAdjustOverallDifficulty is double od) settings["overall_difficulty"] = od;
                if (mods.DifficultyAdjustDrainRate is double hp) settings["drain_rate"] = hp;
                entries.Add(new { acronym, settings });
            }
            else entries.Add(new { acronym });
        }
        if (classic && !mods.Contains(ManiaModId.Classic)) entries.Add(new { acronym = "CL" });
        if (replay.Profile.Style == JudgeStyle.OsuScoreV2 && !mods.Contains(ManiaModId.ScoreV2))
        {
            flags |= 1 << 29;
            entries.Add(new { acronym = "V2" });
        }

        byte[] frames = ReplayFrames.Encode(replay, offset, true);
        void Field(string value) { writer.Write((byte)11); writer.Write(value); }
        writer.Write((byte)3);
        writer.Write(legacy ? 20240901 : 30000019);
        Field(hash.ToLowerInvariant());
        Field(replay.Player.Length == 0 ? "YOKKO" : replay.Player);
        Field(Convert.ToHexString(System.Security.Cryptography.MD5.HashData(frames)).ToLowerInvariant());
        foreach (int count in new[] { hits.Great, hits.Ok, hits.Meh, hits.Perfect, hits.Good, hits.Miss })
            writer.Write(checked((ushort)count));
        writer.Write(summary.Score);
        writer.Write(checked((ushort)summary.Combo));
        writer.Write(hits.Miss == 0 && hits.HoldDrops == 0);
        writer.Write(flags);
        writer.Write((byte)0);
        writer.Write(DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(replay.PlayedAt, 0, 253402300799)).Ticks);
        writer.Write(frames.Length);
        writer.Write(frames);
        writer.Write(-1L);
        if (legacy) return;

        byte[] info = ReplayFrames.Compress(JsonSerializer.SerializeToUtf8Bytes(new
        {
            mods = entries,
            statistics = new { hits.Perfect, hits.Great, hits.Good, hits.Ok, hits.Meh, hits.Miss },
            client_version = "YOKKO"
        }));
        writer.Write(info.Length);
        writer.Write(info);
    }
}
