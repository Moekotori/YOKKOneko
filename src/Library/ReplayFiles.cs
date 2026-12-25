using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;

namespace YokkoNeko.Library;

public static class ReplayFiles
{
    public static (int Index, PlayReplay Replay) Open(string path, IndexedChart[] charts, int selected,
        CancellationToken token)
    {
        using var stream = File.OpenRead(path);
        var replay = ReplayReader.Read(stream, path, token);
        int match = -1;
        for (int i = 0; i < charts.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var chart = charts[i];
            var metadata = chart.Metadata;
            if (metadata.Format != replay.Format || !PlayFiles.Supported(chart)) continue;
            string? key = metadata.Format == ChartFormat.OsuMania ? chart.OsuMd5 : metadata.ReplayKey;
            if (!string.Equals(key, replay.ChartKey, StringComparison.OrdinalIgnoreCase)) continue;
            if (match < 0 || i == selected) match = i;
            if (i == selected) break;
        }
        if (match < 0) throw new InvalidDataException("当前曲库中没有匹配的难度，请先打开原谱面或所在曲库再导入回放");
        var found = charts[match].Metadata;
        replay.ValidateKeys(found.Keys!.Value);
        return (match, replay);
    }
}
