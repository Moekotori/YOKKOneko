using Godot;

namespace YokkoNeko.Gameplay;

// Dimensions have already been checked by RasterHeader. Legacy osu! packs
// sometimes store a BMP (especially a 1px particle) with a .png filename.
internal static class RasterImage
{
    public static Error Decode(Image image, System.ReadOnlySpan<byte> data) => data[0] switch
    {
        0x89 => image.LoadPngFromBuffer(data),
        0xff => image.LoadJpgFromBuffer(data),
        (byte)'B' => image.LoadBmpFromBuffer(data),
        _ => image.LoadWebpFromBuffer(data)
    };
}
