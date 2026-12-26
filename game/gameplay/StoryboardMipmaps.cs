using System;
using System.Threading;
using Godot;

namespace YokkoNeko.Gameplay;

// Match the first three reduced levels of the legacy GL storyboard sampler.
// A normal 2x2 reduction drops the final row/column of an odd-sized texture,
// which moves silhouettes noticeably on small, rapidly changing sprites.
internal static class StoryboardMipmaps
{
    public static void Build(Image image, CancellationToken token)
    {
        int width = image.GetWidth(), height = image.GetHeight();
        if (width == 1 && height == 1 || image.GenerateMipmaps() != Error.Ok) return;
        int count = Math.Min(3, image.GetMipmapCount());
        int first = 0;
        while (first < count && ((width | height) >> first & 1) == 0) first++;
        if (first == count) return;

        // Reuse Godot's levels up to the first uneven reduction. All source
        // formats are uncompressed byte channels from RasterImage.Decode.
        byte[] pixels = image.GetData();
        int channels = (int)(image.GetMipmapOffset(1) / (width * height));
        for (int level = first; level < count; level++)
        {
            token.ThrowIfCancellationRequested();
            Reduce(pixels, (int)image.GetMipmapOffset(level), (int)image.GetMipmapOffset(level + 1),
                Math.Max(1, width >> level), Math.Max(1, height >> level), channels);
        }
        image.SetData(width, height, true, image.GetFormat(), pixels);
    }

    // For a 2n+1 axis, interpolate between the two adjacent pairs at each
    // destination texel centre. The even axis of this filter starts one
    // source texel earlier, with its first pair clamped at the texture edge.
    private static void Reduce(byte[] pixels, int source, int target, int width, int height, int channels)
    {
        int rows = Math.Max(1, height / 2), cols = Math.Max(1, width / 2);
        int stride = width * channels;
        int shiftX = width % 2 == 0 && height % 2 != 0 ? -1 : 0;
        int shiftY = height % 2 == 0 && width % 2 != 0 ? -1 : 0;
        for (int y = 0; y < rows; y++)
        {
            int top = 2 * y + shiftY;
            int y0 = source + Math.Max(0, top) * stride;
            int y1 = source + Math.Min(height - 1, top + 1) * stride;
            int y2 = source + Math.Min(height - 1, top + 2) * stride;
            float fy = height % 2 == 0 ? 0 : (y + .5f) / rows;
            for (int x = 0; x < cols; x++)
            {
                int left = 2 * x + shiftX;
                int x0 = Math.Max(0, left) * channels;
                int x1 = Math.Min(width - 1, left + 1) * channels;
                int x2 = Math.Min(width - 1, left + 2) * channels;
                float fx = width % 2 == 0 ? 0 : (x + .5f) / cols;
                for (int c = 0; c < channels; c++, x0++, x1++, x2++)
                {
                    float a = float.Lerp(pixels[y0 + x0], pixels[y0 + x2], fx) + pixels[y0 + x1];
                    float b = float.Lerp(pixels[y1 + x0], pixels[y1 + x2], fx) + pixels[y1 + x1];
                    float d = float.Lerp(pixels[y2 + x0], pixels[y2 + x2], fx) + pixels[y2 + x1];
                    pixels[target++] = (byte)((float.Lerp(a, d, fy) + b) * .25f + .5f);
                }
            }
        }
    }
}
