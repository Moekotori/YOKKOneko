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
    private readonly record struct Asset(LibraryFile File, bool Full);
    private readonly Dictionary<Slot, CancellationTokenSource> requests = [];
    private readonly Dictionary<Asset, Texture2D> cache = [];
    private readonly LinkedList<Asset> thumbnails = new(), backgrounds = new();
    private readonly SemaphoreSlim decoders = new(2);
    public event Action<int, bool, Texture2D>? Loaded;
    public event Action<int>? Missing;

    public Texture2D? Get(int index, bool full, IndexedChart chart)
    {
        // Data/bt is only a stable thumbnail. Resolve the original event image
        // when a full wallpaper is requested, even if the thumbnail is cached.
        if (chart.Background is { } file && (!full || chart.Sha256 != null))
        {
            var asset = new Asset(file, full);
            if (cache.TryGetValue(asset, out var texture))
            {
                Touch(asset);
                return texture;
            }
        }
        else if (chart.Sha256 != null) return null;
        var slot = new Slot(index, full);
        if (!requests.ContainsKey(slot)) Load(slot, chart);
        return null;
    }

    private void Touch(Asset asset)
    {
        var lru = asset.Full ? backgrounds : thumbnails;
        lru.Remove(asset);
        lru.AddLast(asset);
        if (lru.Count <= (asset.Full ? 2 : 24)) return;
        cache.Remove(lru.First!.Value);
        lru.RemoveFirst();
    }

    public void Retain(int[] ids, int active)
    {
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
        cache.Clear();
        backgrounds.Clear();
        thumbnails.Clear();
    }

    private async void Load(Slot slot, IndexedChart chart)
    {
        using var request = new CancellationTokenSource();
        requests[slot] = request;
        var token = request.Token;
        bool delivered = false;
        try
        {
            if (slot.Full) await Task.Delay(65, token);
            await decoders.WaitAsync(token);
            try
            {
                // Selection often finished reading the same file during the wallpaper delay.
                var file = chart.Background;
                if (file == null || slot.Full && chart.Sha256 == null)
                {
                    var result = details?.Get(slot.Index) ?? await chart.ReadDetailsAsync(token);
                    file = result.Background ?? file;
                }
                if (file == null || token.IsCancellationRequested) return;
                var asset = new Asset(file, slot.Full);
                if (!cache.TryGetValue(asset, out var texture))
                {
                    using var image = await Task.Run(() => Decode(file, slot.Full, token), token);
                    if (image == null || token.IsCancellationRequested) return;
                    texture = ImageTexture.CreateFromImage(image);
                    cache[asset] = texture;
                }
                Touch(asset);
                delivered = true;
                Loaded?.Invoke(slot.Index, slot.Full, texture);
            }
            finally { decoders.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException
            or UnauthorizedAccessException or ArgumentException) { /* Optional art. Retain the fallback. */ }
        catch (Exception ex) { if (!token.IsCancellationRequested) IssueLog.Warn(ex); }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                requests.Remove(slot);
                if (!delivered && slot.Full) Missing?.Invoke(slot.Index);
            }
        }
    }

    private static Image? Decode(LibraryFile file, bool full, CancellationToken token)
    {
        var image = SongArtwork.Read(file, token, DecodeImage);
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
