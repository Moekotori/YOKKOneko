using System.Globalization;
using System.Text;
using SharpCompress.Compressors.LZMA;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Replays;

internal static class ReplayFrames
{
    public static byte[] Encode(PlayReplay replay, double offset, bool osu)
    {
        var frames = new StringBuilder();
        int mask = 0, previous = 0;
        foreach (ref readonly var input in replay.Inputs)
        {
            int at = (int)Math.Round(input.TimeMs + offset);
            if (at is < -60000 or > 86460000)
                throw new InvalidDataException("issue.export.incomplete");
            int bit = 1 << input.Lane;
            if (((mask & bit) != 0) == input.Down) continue;
            mask ^= bit;
            int stamp = osu ? at - previous : at;
            if (osu && stamp == -12345) throw new InvalidDataException("issue.replay.frame");
            frames.Append(CultureInfo.InvariantCulture, $"{stamp}|{mask}");
            frames.Append(osu ? "|0|0," : ",");
            previous = at;
        }
        if (frames.Length == 0) throw new InvalidDataException("issue.export.incomplete");
        if (osu) frames.Append("-12345|0|0|0");
        return Compress(Encoding.ASCII.GetBytes(frames.ToString()));
    }

    public static byte[] Compress(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var encoder = LzmaStream.Create(new LzmaEncoderProperties(false, 1 << 18, 64), false, output))
        {
            output.Write(encoder.Properties);
            output.Write(BitConverter.GetBytes((long)bytes.Length));
            encoder.Write(bytes);
        }
        return output.ToArray();
    }
}
