using System;
using System.IO;
using Godot;
using YokkoNeko.Gameplay;
using YokkoNeko.Import;

namespace YokkoNeko.Bridge;

// Reject oversized files before allocating a native image. Keep the same
// aspect ratio and alpha when preparing a reusable local copy.
public partial class HudPicture : RefCounted
{
    public Image? Decode(byte[] data)
    {
        try
        {
            var (width, height) = RasterHeader.Size(data);
            if (width is < 1 or > 8192 || height is < 1 or > 8192 || (long)width * height > 16 << 20)
                return null;
            var image = new Image();
            if (RasterImage.Decode(image, data) != Error.Ok || image.IsEmpty())
            {
                image.Dispose();
                return null;
            }
            double scale = 1024d / Math.Max(width, height);
            if (scale < 1)
                image.Resize(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)),
                    Image.Interpolation.Bilinear);
            return image;
        }
        catch (InvalidDataException) { return null; }
    }
}
