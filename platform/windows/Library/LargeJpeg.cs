using System;
using Godot;
using SkiaSharp;

namespace YokkoNeko.Windows.Library;

// Decode directly at a JPEG block scale. SongCovers handles the final fit to the texture bounds.
internal static class LargeJpeg
{
    public static Image? Thumbnail(ReadOnlySpan<byte> bytes) => Decode(bytes, 0.125f);
    public static Image? Wallpaper(ReadOnlySpan<byte> bytes) => Decode(bytes, 0.5f);

    private static Image? Decode(ReadOnlySpan<byte> bytes, float scale)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec?.EncodedFormat != SKEncodedImageFormat.Jpeg) return null;
        var size = codec.GetScaledDimensions(scale);
        if (size.Width <= 0 || size.Height <= 0 || (long)size.Width * size.Height > 9L << 20) return null;
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var pixels = new SKBitmap(info);
        if (codec.GetPixels(info, pixels.GetPixels()) != SKCodecResult.Success) return null;
        return Image.CreateFromData(size.Width, size.Height, false, Image.Format.Rgba8, pixels.GetPixelSpan());
    }
}
