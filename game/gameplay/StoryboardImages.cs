using System;
using System.Threading;
using Godot;

namespace YokkoNeko.Gameplay;

// Image decoding runs on the same background job as beatmap preparation.
// Upload and all operations involving the scene tree stay on the main thread.
internal sealed class StoryboardImages : IDisposable
{
    public Image?[] Images { get; private set; } = [];

    public void Decode(byte[]?[] source, CancellationToken token, bool mipmaps = true)
    {
        Images = new Image?[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            if (source[i] is not { Length: > 0 } data) continue;
            source[i] = null;
            var image = new Image();
            var status = RasterImage.Decode(image, data);
            if (status == Error.Ok && !image.IsEmpty())
            {
                Images[i] = image;
                if (mipmaps) StoryboardMipmaps.Build(image, token);
            }
            else image.Dispose();
        }
    }

    public void Dispose()
    {
        foreach (var image in Images) image?.Dispose();
        Images = [];
    }
}
