using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

// CPU-only decode on two workers. Only the latest visible requests can upload a GPU texture.
internal sealed class SongCovers(RecentChartDetails? details = null)
{
    private readonly record struct Slot(int Index, bool Full);
    private readonly Dictionary<Slot, CancellationTokenSource> requests = [];
    // Keep lazy file lookups and failed reads only while their rows are retained.
    private readonly Dictionary<int, LibraryFile?> resolvedThumbnails = [];
    private readonly CoverTextures<LibraryFile> thumbnails = new(24), backgrounds = new(2);
    private readonly SemaphoreSlim decoders = new(2);
    public event Action<int, bool, Variant>? Loaded;
    public event Action<int, bool>? Missing;

    public bool ThumbnailPending(int index) => requests.ContainsKey(new(index, false));

    public Texture2D? Get(int index, bool full, IndexedChart chart, SongIndex? songs = null)
    {
        var file = chart.Background;
        if (!full && resolvedThumbnails.TryGetValue(index, out var resolved))
        {
            if (resolved == null) return null;
            file ??= resolved;
        }
        // Data/bt is only a stable thumbnail. Resolve the original event image
        // when a full wallpaper is requested, even if the thumbnail is cached.
        if (file != null && (!full || chart.Sha256 != null))
        {
            if ((full ? backgrounds : thumbnails).Get(file) is { } texture) return texture;
        }
        else if (chart.Sha256 != null && (full || songs == null || songs.Charts[index].Sha256 != null))
            return null;
        var slot = new Slot(index, full);
        if (!requests.ContainsKey(slot)) Load(slot, chart, file, songs);
        return null;
    }

    public void Retain(int[] ids, int active)
    {
        foreach (int index in resolvedThumbnails.Keys)
            if (Array.IndexOf(ids, index) < 0) resolvedThumbnails.Remove(index);
        foreach (var (slot, request) in requests)
        {
            if (slot.Full ? slot.Index == active : Array.IndexOf(ids, slot.Index) >= 0) continue;
            request.Cancel();
            requests.Remove(slot);
        }
    }

    public void Clear()
    {
        Retain([], -1);
        backgrounds.Clear();
        thumbnails.Clear();
    }

    private async void Load(Slot slot, IndexedChart chart, LibraryFile? file, SongIndex? songs)
    {
        using var request = new CancellationTokenSource();
        requests[slot] = request;
        var token = request.Token;
        bool delivered = false;
        try
        {
            if (slot.Full) await Task.Delay(65, token);
            else await Task.Yield(); // Bind the recycled card before even a cached lookup can signal.
            await decoders.WaitAsync(token);
            try
            {
                if (!slot.Full && file == null && songs != null)
                    file = await songs.ResolveThumbnailAsync(slot.Index, token, details?.Get(slot.Index) ?? chart);
                else if (file == null || slot.Full && chart.Sha256 == null)
                {
                    // Selection often finished reading the same file during the wallpaper delay.
                    var result = details?.Get(slot.Index) ?? await chart.ReadDetailsAsync(token);
                    file = result.Background ?? file;
                }
                if (file == null || token.IsCancellationRequested) return;
                var cache = slot.Full ? backgrounds : thumbnails;
                var texture = cache.Get(file);
                if (texture == null)
                {
                    using var image = await Task.Run(() => Decode(file, slot.Full, token), token);
                    if (image == null || token.IsCancellationRequested) return;
                    texture = cache.Upload(file, image);
                }
                if (!slot.Full && chart.Background == null) resolvedThumbnails[slot.Index] = file;
                delivered = true;
                requests.Remove(slot);
                // The signal argument itself holds a native reference until disposed.
                using var art = Variant.From(texture);
                Loaded?.Invoke(slot.Index, slot.Full, art);
            }
            finally { decoders.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException
            or UnauthorizedAccessException or ArgumentException) { /* Optional art. Retain the fallback. */ }
        catch (Exception ex) { if (!token.IsCancellationRequested) IssueLog.Warn(ex); }
        finally
        {
            if (!delivered && !token.IsCancellationRequested)
            {
                requests.Remove(slot);
                if (!slot.Full) resolvedThumbnails[slot.Index] = null;
                Missing?.Invoke(slot.Index, slot.Full);
            }
        }
    }

    private static Image? Decode(LibraryFile file, bool full, CancellationToken token)
    {
        SongArtwork.Decoder<Image?>? scaled = null;
#if GODOT_WINDOWS
        scaled = full ? Windows.Library.LargeJpeg.Wallpaper : Windows.Library.LargeJpeg.Thumbnail;
#endif
        var image = SongArtwork.Read(file, token, DecodeImage, scaled);
        if (image == null) return null;
        if (token.IsCancellationRequested)
        {
            image.Dispose();
            return null;
        }
        var size = image.GetSize();
        double scale = Math.Min((full ? 2560.0 : 768.0) / size.X, (full ? 1440.0 : 384.0) / size.Y);
        if (scale < 1) image.Resize(Math.Max(1, (int)(size.X * scale)), Math.Max(1, (int)(size.Y * scale)));
        return image;
    }

    private static Image? DecodeImage(ReadOnlySpan<byte> bytes)
    {
        var image = new Image();
        var status = Gameplay.RasterImage.Decode(image, bytes);
        if (status == Error.Ok) return image;
        image.Dispose();
        return null;
    }
}
