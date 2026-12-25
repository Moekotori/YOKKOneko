using System.IO.Compression;
using System.Runtime.InteropServices;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.Replays.ReplayReader;

namespace YokkoNeko.Import.Replays;

internal static class EtternaReplay
{
    private static bool IsKey(string value, char prefix) =>
        value.Length == 41 && value[0] == prefix && value.AsSpan(1).IndexOfAnyExcept(
            "0123456789abcdefABCDEF".AsSpan()) < 0;

    public static bool IsScoreName(string name) => IsKey(name.EndsWith('z') ? name[..^1] : name, 'S');

    // InputData v3 includes actual key transitions. ReplaysV2 note offsets alone do not.
    public static PlayReplay Read(Stream stream, CancellationToken token)
    {
        bool gzip = stream.ReadByte() == 31 && stream.ReadByte() == 139;
        stream.Position = 0;
        using var zip = gzip ? new GZipStream(stream, CompressionMode.Decompress, true) : null;
        using var text = new StringReader(Expand(zip ?? stream, token));
        var header = (text.ReadLine() ?? "").Split(' ', 9, StringSplitOptions.RemoveEmptyEntries);
        if (header.Length != 8 || !IsKey(header[0], 'X') || !IsKey(header[1], 'S') || header[7] != "3")
            throw new InvalidDataException("需要 Etterna InputData v3 原始按键回放");
        double rate = Number(header[2]);
        // Convert to beat-zero-relative time. Restore the matched simfile's own
        // offset at binding, since the chart key does not include #OFFSET.
        double offset = Number(header[3]) + Number(header[4]) * rate;
        var mods = new List<ManiaModId>();
        foreach (string mod in header[5].ToLowerInvariant().Split(','))
        {
            if (mod == "mirror") mods.Add(ManiaModId.Mirror);
            if (mod.Contains("shuffle") || mod is "left" or "right" or "little" or "noholds" or "nomines" or "norolls")
                throw new InvalidDataException("暂不支持此 Etterna 谱面转换");
        }
        var events = new List<PlayInput>();
        while (text.ReadLine() is { } line)
        {
            token.ThrowIfCancellationRequested();
            if (line.Length == 0 || line[0] is 'H' or 'M' or 'X') continue;
            var fields = line.Split(' ', 8, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != 7 || !int.TryParse(fields[0], out var lane) ||
                fields[1] is not ("1" or "0") || events.Count >= MaxEvents)
                throw new InvalidDataException("Etterna 回放按键无效");
            events.Add(new((Number(fields[2]) + offset) * 1000, lane, fields[1] == "1"));
        }
        return new(ChartFormat.Etterna, header[0], "", null, JudgementProfile.Preset(JudgeStyle.Etterna),
            WithRate(mods, rate), CollectionsMarshal.AsSpan(events));
    }
}
