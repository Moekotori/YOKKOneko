using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Replays;

namespace YokkoNeko.Library;

public static class ReplayFiles
{
    public static (int Index, PlayReplay Replay) Open(string path, IndexedChart[] charts, int selected,
        CancellationToken token)
    {
        using var stream = File.OpenRead(path);
        var recording = ReplayReader.Decode(stream, path, token);
        var header = recording.Header;
        int match = new ReplayMatches(charts, [header], token).Find(header, selected);
        if (match < 0) throw new InvalidDataException("issue.replay.chart");
        var found = charts[match].Metadata;
        if (!ReplayMatches.Fits(header, found)) throw new InvalidDataException("issue.replay.keys");
        return (match, recording.Bind(found));
    }
}
