using YokkoNeko.Core;

namespace YokkoNeko.Library.Selection;

// One byte per difficulty, scoped to the current library. A new scan can change
// the shared .osb or a video without changing the difficulty's content hash.
internal sealed class SongVisuals(IndexedChart[] charts)
{
    private const byte Pending = 0, Unavailable = 1, Ready = 2, Storyboard = 4, Video = 8;
    private readonly Lazy<byte[]> flags = new(() => new byte[charts.Length]);

    public bool NeedsRead(int id, bool video) =>
        (video || charts[id].Metadata.Format == ChartFormat.OsuMania) && Volatile.Read(ref flags.Value[id]) == Pending;

    public void Resolve(int id, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        byte value;
        try
        {
            var media = PlayFiles.InspectVisuals(charts[id], token);
            value = (byte)(Ready | (media.Storyboard ? Storyboard : 0) | (media.Video ? Video : 0));
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is InvalidOperationException or FormatException or OverflowException)
        {
            // A missing chart should not match a negative filter either.
            value = Unavailable;
        }
        token.ThrowIfCancellationRequested();
        Volatile.Write(ref flags.Value[id], value);
    }

    public double Value(int id, string field)
    {
        if (field == "storyboard" && charts[id].Metadata.Format != ChartFormat.OsuMania) return 0;
        byte state = Volatile.Read(ref flags.Value[id]);
        if (state is Pending or Unavailable) return double.NaN;
        return (state & (field == "video" ? Video : Storyboard)) != 0 ? 1 : 0;
    }
}
