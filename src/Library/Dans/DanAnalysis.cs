using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Dans;

// Only chart-derived data. Rebuild positions, groups, judge rules and progress on every new snapshot.
internal sealed record DanAnalysis(int DurationMs, int Notes, byte[] Density, DanSong[] Songs, bool SearchedLibrary)
{
    private static readonly DanAnalysis Empty = new(0, 0, [], [], false);

    public static DanAnalysis? Read(IndexedChart chart, DanDefinition definition, bool independent,
        DanMarathons marathons, CancellationToken token)
    {
        PlayChart notes;
        try { notes = PlayFiles.ReadNotes(chart, token); }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException or OverflowException)
        {
            return null; // Retry unavailable files on the next snapshot.
        }
        if (notes.Keys != chart.Metadata.Keys || notes.Count < 2) return Empty;
        bool searched = false;
        var songs = independent ? [] : marathons.Read(notes, chart.Metadata, definition, token, out searched);
        if (!independent && songs.Length < 2) return Empty;
        var preview = ChartPreview.Build(notes, notes.EndMs + 1d, token, includeTimes: false);
        return new(notes.EndMs, notes.Count, preview.Density, songs, searched);
    }
}
