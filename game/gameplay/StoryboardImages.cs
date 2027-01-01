using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Godot;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;

namespace YokkoNeko.Gameplay;

// Image decoding runs on the same background job as beatmap preparation.
// Upload and all operations involving the scene tree stay on the main thread.
internal sealed class StoryboardImages : IDisposable
{
    public Image?[] Images { get; private set; } = [];
    public Dictionary<int, (BgaFrameTimes Timing, Image[] Extra)> Animated { get; } = [];

    public void Decode(byte[]?[] source, CancellationToken token, bool bga)
    {
        Images = new Image?[source.Length];
        int spare = 64 << 20;
        if (bga)
        {
            // PlayAssets reserved a first frame for every referenced image.
            foreach (var item in source)
                if (item != null)
                {
                    var (w, h) = RasterHeader.Size(item, allowGif: true);
                    spare -= w * h;
                }
        }
        for (int i = 0; i < source.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            if (source[i] is not { Length: > 0 } data) continue;
            source[i] = null;
            if (bga && data[0] == 'G')
            {
                try
                {
                    var (w, h) = RasterHeader.Size(data, allowGif: true);
                    var gif = BgaGif.Decode(data, spare + w * h, token);
                    Image Copy(int frame) => Image.CreateFromData(w, h, false, Image.Format.Rgba8, gif.Rgba[frame]);
                    Images[i] = Copy(0);
                    if (gif.Rgba.Length > 1)
                    {
                        var extra = new Image[gif.Rgba.Length - 1];
                        Animated[i] = (gif.Timing, extra);
                        for (int j = 0; j < extra.Length; j++)
                        {
                            token.ThrowIfCancellationRequested();
                            extra[j] = Copy(j + 1);
                        }
                        spare -= extra.Length * w * h;
                    }
                }
                catch (InvalidDataException) { /* Optional corrupt GIF. */ }
                continue;
            }
            var image = new Image();
            var status = RasterImage.Decode(image, data);
            if (status == Error.Ok && !image.IsEmpty())
            {
                Images[i] = image;
                if (!bga) StoryboardMipmaps.Build(image, token);
            }
            else image.Dispose();
        }
    }

    public void Dispose()
    {
        foreach (var image in Images) image?.Dispose();
        foreach (var clip in Animated.Values)
            foreach (var image in clip.Extra) image?.Dispose();
        Animated.Clear();
        Images = [];
    }
}
