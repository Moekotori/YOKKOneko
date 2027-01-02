namespace YokkoNeko.Library.Selection;

// Stable summaries without a Data/bt image only reveal their background in the .osu.
public static class SongThumbnails
{
    public static async Task<LibraryFile?> ResolveThumbnailAsync(this SongIndex songs, int index,
        CancellationToken token, IndexedChart? selected = null)
    {
        token.ThrowIfCancellationRequested();
        var chart = selected ?? songs.Charts[index];
        if (await BackgroundAsync(chart, token).ConfigureAwait(false) is { } image) return image;
        foreach (int other in songs.GroupOf(index).Charts)
        {
            token.ThrowIfCancellationRequested();
            if (other == index) continue;
            if (await BackgroundAsync(songs.Charts[other], token).ConfigureAwait(false) is { } fallback)
                return fallback;
        }
        return null;
    }

    private static async Task<LibraryFile?> BackgroundAsync(IndexedChart chart, CancellationToken token)
    {
        if (chart.Background != null || chart.Sha256 != null) return chart.Background;
        try { return (await chart.ReadDetailsAsync(token).ConfigureAwait(false)).Background; }
        catch (Exception e) when (ScanBuilder.FileError(e)) { return null; }
    }
}
