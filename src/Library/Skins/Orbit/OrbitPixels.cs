using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Small reusable RGBA surfaces generated during preparation, never on a draw call.
internal static class OrbitPixels
{
    private static SkinPixels Paint(int width, int height, Func<int, int, uint> sample)
    {
        var data = new byte[width * height * 4];
        for (int y = 0, p = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            var rgba = sample(x, y);
            data[p++] = (byte)(rgba >> 24);
            data[p++] = (byte)(rgba >> 16);
            data[p++] = (byte)(rgba >> 8);
            data[p++] = (byte)rgba;
        }
        return new(width, height, [data]);
    }

    private static uint Tint(uint color, double gain, double white = 0, double opacity = 1)
    {
        uint Channel(int bit) => (uint)Math.Clamp(((color >> bit) & 255) * gain + 255 * white, 0, 255);
        return Channel(24) << 24 | Channel(16) << 16 | Channel(8) << 8 | (uint)(255 * Math.Clamp(opacity, 0, 1));
    }

    public static SkinPixels Note(int width, uint light, bool hold) => Paint(width * 2, 36, (x, y) =>
    {
        int edge = Math.Min(x, width * 2 - 1 - x);
        if (edge + Math.Min(y, 35 - y) < 5) return 0;
        if (y < 2 || edge < 2 || y > 33) return 0x02040aff;
        if (y < 5 || edge < 4) return Tint(light, .52, .48);
        if (y > 29) return Tint(light, .56);
        if (hold && (edge is >= 9 and < 14 || y is 16 or 17)) return Tint(light, .36);
        double shine = Math.Max(0, 1 - Math.Abs(11 - y) / 7d);
        return Tint(light, .84 + .15 * Math.Cos(y * .21), .42 * shine + (y > 26 ? .14 : 0));
    });

    public static SkinPixels Ribbon(uint light, bool active) => Paint(96, active ? 16 : 1, (x, y) =>
    {
        int edge = Math.Min(x, 95 - x);
        if (edge < 4) return 0;
        double wave = active ? .5 + .5 * Math.Cos(Math.Tau * (edge / 48d - y / 16d)) : 0;
        double shade = edge < 9 ? 1 : .45 + .23 * Math.Cos(x * .13);
        return Tint(light, shade + .35 * wave, wave * .18, active ? 1 : .85);
    });

    public static SkinPixels Keycap(bool raised) => Paint(96, 128, (x, y) =>
    {
        int edge = Math.Min(x, 95 - x);
        if (edge + Math.Min(y, 127 - y) < 6) return 0;
        if (edge < 2 || y < 2 || y > 125) return 0x01040aff;
        if (y < 5) return raised ? 0x7a9ac5ff : 0xffffffff;
        uint baseColor = raised ? 0x294373ff : 0xc5d3e4ff;
        if (y > 111) return Tint(baseColor, y == 112 ? 1.35 : .62 - .012 * (y - 112));
        if (edge < 5) return Tint(baseColor, .72);
        double glow = Math.Max(0, 1 - Math.Abs(y + x * .16 - 28) / 23);
        return Tint(baseColor, .7 + .29 * y / 112 + .32 * glow, raised ? .08 * glow : .04);
    });

    public static SkinPixels Beam(uint light) => Paint(48, 192, (x, y) =>
    {
        double center = Math.Abs(x - 23.5) / 24;
        double t = y / 191d;
        return Tint(light, 1, .62 * Math.Pow(t, 8), t * t * (.54 + .46 * Math.Pow(center, 5)));
    });

    public static SkinPixels Flare() => Paint(192, 96, (x, y) =>
    {
        double a = (x - 95.5) / 96, b = (y - 47.5) / 48;
        return Tint(0xffffffff, 1, opacity: Math.Exp(-6 * (a * a + b * b)) + Math.Exp(-5 * a * a - 58 * Math.Abs(b)));
    });

    // Machined platter, vinyl grooves, strobe markings and a red cue stripe.
    public static SkinPixels Disc() => Paint(256, 256, (x, y) =>
    {
        double dx = x - 127.5, dy = y - 127.5;
        double r = Math.Sqrt(dx * dx + dy * dy), a = Math.Atan2(dx, -dy);
        if (r > 127) return 0;
        double shine = Math.Pow(Math.Cos(a + .52), 6);
        if (r > 119) return Tint(0xd8edffff, .4 + shine * .58 + .13 * Math.Cos(r * 1.1));
        if (r > 104) return Math.Cos(64 * a) > .36 && r is > 108 and < 116 ? 0xe5f6ffff : 0x263449ff;
        if (r > 101) return 0x02050bff;
        if (r > 41 && Math.Abs(dx) < 4 && dy < 0) return 0xff3855ff;
        if (r > 42) return Tint(0x3e556dff, .39 + .57 * shine + .14 * Math.Cos(r * 1.62));
        if (r > 39 || r < 10) return 0xf2fcffff;
        if (r > 30) return 0xff3458ff;
        return 0x121d30ff;
    });
}
