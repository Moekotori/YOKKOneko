using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Bridge;

// Only the current result page can publish textures. The cache belongs to the open browser.
internal sealed class DownloadCovers
{
    private readonly SemaphoreSlim slots = new(4);
    private readonly Dictionary<Uri, Texture2D> cache = [];
    private readonly LinkedList<Uri> order = [];
    private CancellationTokenSource? page;

    public Texture2D? Cached(Uri? key) => key != null && cache.TryGetValue(key, out var image) ? image : null;

    public void Cancel(bool discard = false)
    {
        var previous = page;
        page = null;
        previous?.Cancel();
        if (!discard) return;
        order.Clear();
        cache.Clear();
    }

    public Task LoadAsync(ChartDownloads downloads, ChartOffer[] items, Action<int, Texture2D> ready, Uri? index = null) =>
        LoadAsync(downloads, Array.ConvertAll(items, item => (item.ThumbnailKey, item.Thumbnail)), ready, index);

    public async Task LoadAsync(ChartDownloads downloads, (Uri? Key, Uri? Image)[] items, Action<int, Texture2D> ready,
        Uri? index = null)
    {
        Cancel();
        using var batch = new CancellationTokenSource();
        page = batch;
        var tasks = new List<Task>();
        var missing = new List<int>();
        for (int i = 0; i < items.Length && page == batch; i++)
        {
            if (items[i].Key is not { } key) continue;
            if (index != null && items[i].Image == null && !cache.ContainsKey(key)) missing.Add(i);
            else tasks.Add(LoadOne(i, key, items[i].Image, batch.Token));
        }
        if (missing.Count > 0) tasks.Add(LoadMissing(index!));
        try { await Task.WhenAll(tasks); }
        finally { if (page == batch) page = null; }

        async Task LoadMissing(Uri directory)
        {
            Dictionary<Uri, Uri> images;
            try { images = await downloads.CoversAsync(directory, batch.Token); }
            catch (Exception ex) when (ex is OperationCanceledException or DownloadException or HttpRequestException
                or IOException or ObjectDisposedException) { return; }
            var pending = new List<Task>();
            foreach (int slot in missing)
            {
                if (page != batch) break;
                if (items[slot].Key is { } key && images.TryGetValue(key, out var address))
                    pending.Add(LoadOne(slot, key, address, batch.Token));
            }
            await Task.WhenAll(pending);
        }

        async Task LoadOne(int index, Uri key, Uri? address, CancellationToken token)
        {
            try
            {
                if (!cache.TryGetValue(key, out var texture))
                {
                    if (address == null) return;
                    await slots.WaitAsync(token);
                    try
                    {
                        var bytes = await downloads.ThumbnailAsync(address, token);
                        using var image = await Task.Run(() => Decode(bytes), token);
                        if (image == null || token.IsCancellationRequested) return;
                        texture = ImageTexture.CreateFromImage(image);
                        cache[key] = texture;
                    }
                    finally { slots.Release(); }
                }
                if (token.IsCancellationRequested) return;
                order.Remove(key);
                order.AddLast(key);
                if (order.Count > 64)
                {
                    cache.Remove(order.First!.Value);
                    order.RemoveFirst();
                }
                ready(index, texture);
            }
            catch (Exception ex) when (ex is OperationCanceledException or DownloadException or HttpRequestException
                or IOException or InvalidDataException or ObjectDisposedException)
            {
                // A missing image leaves the sleeve visible and never interrupts browsing.
            }
        }
    }

    private static Image? Decode(byte[] bytes)
    {
        var (width, height) = RasterHeader.Size(bytes);
        if (width is < 1 or > 2048 || height is < 1 or > 1024) return null;
        var image = new Image();
        if (Gameplay.RasterImage.Decode(image, bytes) == Error.Ok)
        {
            // Wide osu! banners need their horizontal detail in the enlarged view.
            // Budget the same number of pixels as a 640x360 image, regardless of aspect.
            double scale = Math.Min(Math.Sqrt(640.0 * 360 / (width * height)), Math.Min(1024.0 / width, 512.0 / height));
            if (scale < 1)
                image.Resize(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)), Image.Interpolation.Bilinear);
            image.GenerateMipmaps();
            return image;
        }
        image.Dispose();
        return null;
    }
}
