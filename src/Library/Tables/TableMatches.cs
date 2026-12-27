using YokkoNeko.Core;
using YokkoNeko.Import.Tables;

namespace YokkoNeko.Library.Tables;

public sealed record TableSong(BmsEntry Song, int Index);
public sealed record TableLevel(string Name, TableSong[] Songs, TableSong[] Missing);
public sealed record TableMatches(string Name, TableLevel[] Levels, int Total, int Missing)
{
    public static TableMatches Match(BmsTable table, IndexedChart[] charts, CancellationToken token)
    {
        var installed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < charts.Length; ++i)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            var chart = charts[i];
            if (chart.Metadata.Format != ChartFormat.Bms) continue;
            if (chart.Sha256 is { Length: 64 } sha) installed.TryAdd(sha, i);
            if (chart.Metadata.BmsMd5 is { Length: 32 } md5) installed.TryAdd(md5, i);
        }
        TableLevel[] levels = new TableLevel[table.Folders.Length];
        int total = 0, missing = 0;
        for (int i = 0; i < levels.Length; ++i)
        {
            token.ThrowIfCancellationRequested();
            var folder = table.Folders[i];
            var songs = Array.ConvertAll(folder.Songs, song => new TableSong(song,
                installed.TryGetValue(song.Sha256, out int index) ? index : installed.GetValueOrDefault(song.Md5, -1)));
            var absent = Array.FindAll(songs, item => item.Index < 0);
            levels[i] = new(folder.Name, songs, absent);
            total += songs.Length;
            missing += absent.Length;
        }
        return new(table.Name, levels, total, missing);
    }
}
