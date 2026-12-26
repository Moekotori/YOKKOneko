using System.IO;
using Godot;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.App;

public partial class SkinLibrary : Bridge.SkinBridge
{
    public override void _Ready()
    {
        string folder = ProjectSettings.GlobalizePath("user://skins");
#if GODOT_WINDOWS
        var store = new SkinStore(folder, Decode, Library.LazerSkins.Open);
        Bind(new SkinSession(store, (paths, token) =>
            SkinBatch.Install(store, paths ?? Library.LocalSkinLocations.Find(token), token)));
#else
        Bind(new SkinSession(new SkinStore(folder, Decode)));
#endif
    }

    // Worker-local CPU images only. Texture creation belongs to the main thread.
    private static SkinPixels Decode(byte[] bytes, bool singleTexture)
    {
        using var image = new Image();
        var result = Gameplay.RasterImage.Decode(image, bytes);
        if (result != Error.Ok) throw new InvalidDataException("无法解码皮肤图片。");
        image.Convert(Image.Format.Rgba8);
        int width = image.GetWidth(), height = image.GetHeight();
        const int rows = 4096;
        // Godot's menu controls take a single texture. Only fit oversized interface art.
        // Stage masks, digits and long note textures keep their original pixels and padding.
        int edge = System.Math.Max(width, height);
        if (singleTexture && edge > rows)
        {
            width = System.Math.Max(1, width * rows / edge);
            height = System.Math.Max(1, height * rows / edge);
            image.Resize(width, height, Image.Interpolation.Bilinear);
        }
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
