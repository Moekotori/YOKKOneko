using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;

namespace YokkoNeko.Library.Replays;

// Malody 4.x Key uses length-prefixed UTF-8, integer milliseconds and PC judge levels A–E.
internal static class MalodyExport
{
    public static JudgementProfile Profile(JudgementProfile source) => source.Family == JudgeFamily.Malody
        ? new(JudgeStyle.MalodyPc, source.Level) : JudgementProfile.Preset(JudgeStyle.MalodyPc);

    private static int Flags(ManiaModSet mods)
    {
        int flags = mods.PlaybackRate switch
        {
            1 => 0, 1.2 => 16, 1.5 => 32, .8 => 256,
            _ => throw new InvalidDataException("issue.export.mods")
        };
        foreach (var mod in mods.Mods)
            flags |= mod switch
            {
                ManiaModId.Mirror => 4, ManiaModId.ConstantSpeed => 8, ManiaModId.Hidden => 64,
                ManiaModId.DoubleTime or ManiaModId.HalfTime or ManiaModId.Nightcore or ManiaModId.Daycore => 0,
                _ => throw new InvalidDataException("issue.export.mods")
            };
        return flags;
    }

    public static void Write(BinaryWriter writer, ChartMetadata chart, PlayReplay replay, int level,
        ReplaySummary summary, Result hits, double origin)
    {
        void Text(string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value);
            if (bytes.Length > 1048576) throw new InvalidDataException("issue.replay.string");
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

        int flags = Flags(replay.Mods);
        Text("mr format head");
        writer.Write(1);
        Text(chart.ReplayKey!.ToLowerInvariant());
        Text(chart.Difficulty);
        Text(chart.Title);
        Text(chart.Artist);
        writer.Write(summary.Score);
        writer.Write(summary.Combo);
        writer.Write(hits.Perfect);
        writer.Write(hits.Great);
        writer.Write(hits.Good);
        writer.Write(hits.Miss);
        writer.Write(hits.HoldDrops);
        writer.Write(flags);
        writer.Write(level);
        Text("mr data");
        writer.Write(1);
        writer.Write(replay.Inputs.Length);
        writer.Write((byte)0);
        writer.Write(checked((int)replay.PlayedAt));
        writer.Write(0);

        // Malody resolves releases first. Reject a tap that would invert after rounding.
        int previous = -1, pressedAtTime = 0;
        foreach (ref readonly var input in replay.Inputs)
        {
            int at = (int)Math.Round(input.TimeMs + origin);
            if (at != previous) pressedAtTime = 0;
            int bit = 1 << input.Lane;
            if (at < 0 || !input.Down && (pressedAtTime & bit) != 0)
                throw new InvalidDataException("issue.export.incomplete");
            if (input.Down) pressedAtTime |= bit;
            writer.Write(at);
            writer.Write(input.Down ? (byte)1 : (byte)2);
            writer.Write((byte)input.Lane);
            previous = at;
        }
    }
}
