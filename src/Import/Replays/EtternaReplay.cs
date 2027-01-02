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
    internal static bool IsChartKey(string name) => IsKey(name, 'X');

    // InputData v3 includes actual key transitions. ReplaysV2 note offsets alone do not.
    public static ReplayRecording Read(Stream stream, CancellationToken token)
    {
        bool gzip = stream.ReadByte() == 31 && stream.ReadByte() == 139;
        stream.Position = 0;
        using var zip = gzip ? new GZipStream(stream, CompressionMode.Decompress, true) : null;
        using var text = new StringReader(Expand(zip ?? stream, token));
        var header = (text.ReadLine() ?? "").Split(' ', 9, StringSplitOptions.RemoveEmptyEntries);
        if (header.Length != 8 || !IsChartKey(header[0]) || !IsKey(header[1], 'S') || header[7] != "3")
            throw new InvalidDataException("issue.etterna.input");
        double rate = Number(header[2]);
        // Convert to beat-zero-relative time. Restore the matched simfile's own
        // offset at binding, since the chart key does not include #OFFSET.
        double offset = Number(header[3]) + Number(header[4]) * rate;
        var mods = new List<ManiaModId>();
        var profile = JudgementProfile.Preset(JudgeStyle.Etterna);
        foreach (string mod in header[5].ToLowerInvariant().Split(','))
        {
            if (mod == "mirror") mods.Add(ManiaModId.Mirror);
            if (mod == "nomines") profile = profile with { MinesEnabled = false };
            if (mod.Contains("shuffle") || mod is "left" or "right" or "little" or "noholds" or "norolls")
                throw new InvalidDataException("issue.etterna.convert");
        }
        var events = new List<PlayInput>();
        while (text.ReadLine() is { } line)
        {
            token.ThrowIfCancellationRequested();
            if (line.Length == 0 || line[0] is 'H' or 'M' or 'X') continue;
            var fields = line.Split(' ', 8, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != 7 || !int.TryParse(fields[0], out var lane) ||
                fields[1] is not ("1" or "0") || events.Count >= MaxEvents)
                throw new InvalidDataException("issue.etterna.input_invalid");
            events.Add(new((Number(fields[2]) + offset) * 1000, lane, fields[1] == "1"));
        }
        var replay = new PlayReplay(ChartFormat.Etterna, header[0], "", null, profile,
            WithRate(mods, rate), CollectionsMarshal.AsSpan(events));
        return ReplayRecording.Direct(ReplaySource.Etterna, replay) with
        {
            EtternaFileName = gzip ? header[1] + "z" : header[1]
        };
    }
}
