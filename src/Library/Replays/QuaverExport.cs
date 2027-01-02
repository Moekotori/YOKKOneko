using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;

namespace YokkoNeko.Library.Replays;

internal static class QuaverExport
{
    public static void Write(BinaryWriter writer, string key, int keys, PlayReplay replay,
        ReplaySummary summary, Result hits, double origin)
    {
        long flags = replay.Profile.MinesEnabled ? 0 : 1L << 45;
        foreach (var mod in replay.Mods.Mods)
            flags |= mod switch
            {
                ManiaModId.ConstantSpeed => 1L, ManiaModId.NoFail => 1L << 21,
                ManiaModId.HoldOff => 1L << 22, ManiaModId.Mirror => 1L << 31,
                ManiaModId.HalfTime or ManiaModId.DoubleTime or ManiaModId.Nightcore or ManiaModId.Daycore => 0,
                _ => throw new InvalidDataException("issue.export.mods")
            };
        if (replay.Mods.PlaybackRate != 1)
        {
            int bit = Enumerable.Range(1, 42).FirstOrDefault(i =>
                Math.Abs(QuaverReplay.RatePercent(i) / 100d - replay.Mods.PlaybackRate) < 1e-6);
            if (bit == 0) throw new InvalidDataException("issue.export.mods");
            flags |= 1L << bit;
        }

        byte[] frames = ReplayFrames.Encode(replay, origin, false);
        long played = Math.Clamp(replay.PlayedAt, 0, 253402300799);
        writer.Write("0.0.3");
        writer.Write(key.Length == 32 ? key.ToLowerInvariant() : key);
        writer.Write(Convert.ToHexString(System.Security.Cryptography.MD5.HashData(frames)).ToLowerInvariant());
        writer.Write(replay.Player.Length == 0 ? "YOKKO" : replay.Player);
        writer.Write(DateTimeOffset.FromUnixTimeSeconds(played).ToString("MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture));
        writer.Write(played * 1000);
        writer.Write(keys == 4 ? 1 : 2);
        writer.Write(flags);
        writer.Write(summary.Score);
        writer.Write((float)(hits.Accuracy * 100));
        writer.Write(summary.Combo);
        foreach (int count in new[] { hits.Perfect, hits.Great, hits.Good, hits.Ok, hits.Meh, hits.Miss, 0, 0 })
            writer.Write(count);
        writer.Write(-1);
        writer.Write(frames);
    }
}
