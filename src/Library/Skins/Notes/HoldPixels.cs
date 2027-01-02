using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

internal enum HoldEnd { Round, Flat, Pointed }

// Keep the same RGB even in transparent texels. Linear filtering would
// otherwise draw a dark semicircle where the rounded end overlaps the body.
internal static class HoldPixels
{
    public static SkinPixels End(HoldEnd shape, int halfWidth, bool held)
    {
        const int width = 160;
        int height = shape switch { HoldEnd.Flat => 2, HoldEnd.Pointed => 84, _ => 2 * halfWidth };
        byte grey = held ? (byte)195 : (byte)175;
        bool arrow = shape == HoldEnd.Pointed;
        var data = new byte[width * height * 4];
        for (int y = 0, p = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float dx = x + .5f - width / 2;
            float dy = y + .5f - height / 2;
            // The body covers the inner half of the cap in either scroll direction.
            float distance = shape switch
            {
                HoldEnd.Flat => Math.Abs(dx),
                HoldEnd.Pointed => Math.Abs(dx) + (Math.Abs(dy) - .5f) * halfWidth / (height / 2 - 1),
                _ => MathF.Sqrt(dx * dx + dy * dy)
            };
            float coverage = Math.Clamp(halfWidth + .5f - distance, 0, 1);
            data[p++] = arrow ? grey : held ? (byte)165 : (byte)130;
            data[p++] = arrow ? grey : held ? (byte)163 : (byte)127;
            data[p++] = arrow ? grey : held ? (byte)177 : (byte)139;
            data[p++] = (byte)MathF.Round(255 * coverage);
        }
        return new(width, height, [data]);
    }
}
