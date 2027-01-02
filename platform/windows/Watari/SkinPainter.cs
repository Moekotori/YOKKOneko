using System.Runtime.InteropServices;
using System.Text.Json;
using SkiaSharp;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Windows.Watari;

// Worker-local counterpart of Watari's CanvasPainter. Render onto premultiplied
// surfaces so rotations and resampling retain smooth transparent edges.
internal sealed class SkinPainter(CancellationToken token) : IDisposable
{
    private const int MaxPixels = 16 << 20;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.None);
    private readonly Dictionary<int, SKBitmap> cache = new();
    private long pixelsLeft = 32L << 20;
    private long workLeft = 192L << 20;

    private static int Area(int w, int h)
    {
        if (w is < 1 or > 32768 || h is < 1 or > 131072 || (long)w * h > MaxPixels)
            throw new InvalidDataException("issue.skin.image_size");
        return w * h;
    }

    private void Reserve(int width, int height)
    {
        token.ThrowIfCancellationRequested();
        if ((pixelsLeft -= Area(width, height)) < 0) throw new InvalidDataException("issue.skin.textures");
    }

    public SKBitmap Sheet(int id, SkinPixels sheet)
    {
        if (cache.TryGetValue(id, out var found)) return found;
        Reserve(sheet.Width, sheet.Height);
        var result = new SKBitmap(sheet.Width, sheet.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        cache[id] = result;
        int offset = 0;
        foreach (var strip in sheet.Strips)
        {
            if (strip.Length > result.ByteCount - offset) throw new InvalidDataException("issue.skin.image_size");
            Marshal.Copy(strip, 0, result.GetPixels() + offset, strip.Length);
            offset += strip.Length;
        }
        if (offset != result.ByteCount) throw new InvalidDataException("issue.skin.image_size");
        result.NotifyPixelsChanged();
        return result;
    }

    public SKBitmap Decode(int id, byte[] bytes)
    {
        if (cache.TryGetValue(id, out var found)) return found;
        var (width, height) = RasterHeader.Size(bytes);
        Reserve(width, height);
        using var codec = SKCodec.Create(new SKMemoryStream(bytes));
        if (codec == null || codec.Info.Width != width || codec.Info.Height != height)
            throw new InvalidDataException("skins.decode_error");
        return cache[id] = SKBitmap.Decode(codec) ?? throw new InvalidDataException("skins.decode_error");
    }

    public static byte[] Png(SKBitmap bitmap)
    {
        // Straight-alpha renderers interpolate RGB even at transparent texels.
        // Extend the nearest edge colour by one pixel so caps join without a dark seam.
        using var straight = bitmap.AlphaType == SKAlphaType.Premul ? Straight(bitmap) : null;
        if (straight != null)
        {
            var pixels = MemoryMarshal.Cast<byte, uint>(straight.GetPixelSpan());
            int width = straight.Width;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i] >> 24 != 0) continue;
                uint neighbour = i >= width ? pixels[i - width] : 0;
                if (neighbour >> 24 == 0 && i + width < pixels.Length) neighbour = pixels[i + width];
                if (neighbour >> 24 == 0 && i % width != 0) neighbour = pixels[i - 1];
                if (neighbour >> 24 == 0 && (i + 1) % width != 0) neighbour = pixels[i + 1];
                pixels[i] = neighbour & 0xffffff;
            }
            straight.NotifyPixelsChanged();
        }
        using var data = (straight ?? bitmap).Encode(SKEncodedImageFormat.Png, 100);
        return data?.ToArray() ?? throw new InvalidDataException("issue.skin.convert");
    }

    private static SKBitmap Straight(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        var data = new SKBitmap(bitmap.Width, bitmap.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        if (image.ReadPixels(data.Info, data.GetPixels(), data.RowBytes, 0, 0)) return data;
        data.Dispose();
        throw new InvalidDataException("issue.skin.convert");
    }

    public static byte[] Rgba(SKBitmap bitmap)
    {
        using var data = Straight(bitmap);
        return data.Bytes;
    }

    private sealed record Point(float X, float Y);
    private sealed record Parts(int Width, int Height, Layer[] Layers);
    private sealed record Art(float Width, float Height, int? File, Parts? Parts, Point? Crop,
        bool Flip, float Turn, string? Shape, float[]? Colour);
    private sealed record Layer(Art Art, float X, float Y, float Width, float Height,
        float Alpha = 1, float[]? Tint = null);

    public SKBitmap Draw(int w, int h, string json, Func<int, SKBitmap> resolve)
        => Render(w, h, JsonSerializer.Deserialize<Layer[]>(json, Json)!, resolve, 0);

    private SKBitmap Render(int width, int height, Layer[] layers, Func<int, SKBitmap> resolve, int depth)
    {
        token.ThrowIfCancellationRequested();
        if (depth > 8 || layers.Length > 2048 || (workLeft -= Area(width, height)) < 0)
            throw new InvalidDataException("issue.skin.resource_size");
        var result = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        try
        {
            using var canvas = new SKCanvas(result);
            canvas.Clear(SKColors.Transparent);
            foreach (var layer in layers)
            {
                token.ThrowIfCancellationRequested();
                var art = layer.Art;
                float w = layer.Width, h = layer.Height;
                if (w == 0 || h == 0 || layer.Alpha <= 0) continue;
                int state = canvas.Save();
                canvas.Translate(layer.X + w / 2, layer.Y + h / 2);
                canvas.Scale(w < 0 ? -1 : 1, (h < 0 ^ art.Flip) ? -1 : 1);
                if (art.Turn != 0) canvas.RotateDegrees(art.Turn);
                w = Math.Abs(w);
                h = Math.Abs(h);
                var box = SKRect.Create(-w / 2, -h / 2, w, h);
                using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha(Byte(layer.Alpha * 255)) };
                if (art.Shape != null)
                    Shape(canvas, box, art, paint, layer.Alpha);
                else
                {
                    using var nested = art.Parts is { } parts
                        ? Render(parts.Width, parts.Height, parts.Layers, resolve, depth + 1) : null;
                    var bitmap = nested ?? resolve(art.File ?? throw new InvalidDataException("issue.skin.image_missing"));
                    var crop = SKRect.Create(art.Crop?.X ?? 0, art.Crop?.Y ?? 0, art.Width, art.Height);
                    using var filter = layer.Tint is [var r, var g, var b, var a]
                        ? SKColorFilter.CreateBlendMode(new SKColor(Byte(r), Byte(g), Byte(b), Byte(a)), SKBlendMode.Modulate)
                        : null;
                    paint.ColorFilter = filter;
                    using var image = SKImage.FromBitmap(bitmap);
                    canvas.DrawImage(image, crop, box, Sampling, paint);
                }
                canvas.RestoreToCount(state);
            }
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    private static byte Byte(float value) => (byte)Math.Clamp(MathF.Round(value), 0, 255);
    private static void Shape(SKCanvas canvas, SKRect rect, Art art, SKPaint paint, float alpha)
    {
        if (art.Colour is [var r, var g, var b, var a])
            paint.Color = new SKColor(Byte(r), Byte(g), Byte(b), Byte(a * alpha));
        switch (art.Shape)
        {
            case "circle": canvas.DrawOval(0, 0, rect.Width * .47f, rect.Height * .47f, paint); break;
            case "bar":
                rect.Inflate(-.03f * rect.Width, -.06f * rect.Height);
                canvas.DrawRect(rect, paint);
                break;
            case "arrow":
                canvas.Scale(rect.Width, rect.Height);
                using (var path = new SKPath())
                {
                    path.AddPoly([new(0, .45f), new(-.45f, 0), new(-.18f, 0), new(-.18f, -.45f),
                        new(.18f, -.45f), new(.18f, 0), new(.45f, 0)], true);
                    canvas.DrawPath(path, paint);
                }
                break;
            default: canvas.DrawRect(rect, paint); break;
        }
    }

    public void Dispose()
    {
        foreach (var bitmap in cache.Values) bitmap.Dispose();
        cache.Clear();
    }
}
