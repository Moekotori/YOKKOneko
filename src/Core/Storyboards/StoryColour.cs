using System.Numerics;

namespace YokkoNeko.Core.Storyboards;

// Script and canvas channels are sRGB. osu! interpolates the endpoints in
// linear light. Alpha has its own command and stays linear throughout.
internal static class StoryColour
{
    public static Vector3 Lerp(Vector3 from, Vector3 to, float t)
    {
        float r = Channel(from.X, to.X, t);
        // Large grids often animate thousands of identical greyscale fades.
        float g = from.Y == from.X && to.Y == to.X ? r : Channel(from.Y, to.Y, t);
        float b = from.Z == from.X && to.Z == to.X ? r : Channel(from.Z, to.Z, t);
        return new(r, g, b);
    }

    private static float Channel(float from, float to, float t)
    {
        if (from == to || t == 0) return from;
        if (t == 1) return to;
        float value = float.Lerp(Linear(from), Linear(to), t);
        if (value <= 0 || value >= 1) return Math.Clamp(value, 0, 1);
        return value <= .0031308f ? value * 12.92f : 1.055f * MathF.Pow(value, 1 / 2.4f) - .055f;
    }

    private static float Linear(float value) => value >= 1 ? 1 :
        value <= .04045f ? value / 12.92f : MathF.Pow((value + .055f) / 1.055f, 2.4f);
}
