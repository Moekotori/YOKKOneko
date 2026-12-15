using System.IO;
using Godot;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.App;

public partial class SkinLibrary : Bridge.SkinBridge
{
    public override void _Ready() =>
        Bind(new SkinSession(new SkinStore(ProjectSettings.GlobalizePath("user://skins"), Decode)));

    // Worker-local CPU images only. Texture creation belongs to the main thread.
    private static SkinPixels Decode(byte[] bytes)
    {
        using var image = new Image();
        var result = bytes[0] switch
        {
            0x89 => image.LoadPngFromBuffer(bytes),
            0xff => image.LoadJpgFromBuffer(bytes),
            _ => image.LoadWebpFromBuffer(bytes)
        };
        if (result != Error.Ok) throw new InvalidDataException("无法解码皮肤图片。");
        image.Convert(Image.Format.Rgba8);
        int width = image.GetWidth(), height = image.GetHeight();
        const int rows = 4096;
        if (height <= rows) return new(width, height, [image.GetData()]);
        var strips = new byte[(height + rows - 1) / rows][];
        for (int y = 0; y < height; y += rows)
        {
            using var part = image.GetRegion(new Rect2I(0, y, width, System.Math.Min(rows, height - y)));
            strips[y / rows] = part.GetData();
        }
        return new(width, height, strips);
    }
}
