using System.IO;
using System.Runtime.InteropServices;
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
        var converter = RuntimeInformation.ProcessArchitecture == Architecture.X64
            ? new Windows.Watari.SkinConverter() : null;
        var store = new SkinStore(folder, Decode, Library.LazerSkins.Open, converter);
        Bind(new SkinSession(store, (paths, token) =>
            SkinBatch.Install(store, paths ?? Library.LocalSkinLocations.Find(token), token),
            (path, id, token) => ActiveSkinImport.Prepare(store, path, id, token),
            (source, entries, token) => SkinBatch.InstallEntries(store, Library.OsuSkinCatalog.Targets(source, entries), token)));
#else
        Bind(new SkinSession(new SkinStore(folder, Decode)));
#endif
    }

    // Worker-local CPU images only. Texture creation belongs to the main thread.
    private static SkinPixels Decode(byte[] bytes)
    {
        using var image = new Image();
        var result = Gameplay.RasterImage.Decode(image, bytes);
        if (result != Error.Ok) throw new InvalidDataException("skins.decode_error");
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
