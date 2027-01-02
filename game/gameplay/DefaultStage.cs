using System;
using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

// Shared with the layout editor so the sample lanes match the user's width and hit line.
internal static class DefaultStage
{
    private static readonly Color Mint = new("60f3e0"), Pink = new("ff86ad"), Sky = new("96cbff");
    public static readonly Color Ink = new("122344");
    internal const float KeyBottom = 103;

    public static float Column(int count, float width, float scale) =>
        Math.Min((count == 4 ? 154 : count > 8 ? 1050f / count : 120) * scale, width / Math.Max(1, count));
    public static float Line(float height, float shift) => height * (ManiaScroll.DefaultHitFraction + shift / 480f);

    public static void Background(CanvasItem canvas, float left, float width, float height, bool split)
    {
        canvas.DrawRect(new(left - 9, 0, width + 18, height), Colors.Black);
        if (split) canvas.DrawRect(new(left + width / 2 - 2, 0, 4, height), new Color(0x8194b8ffu));
    }

    public static Color Accent(int stripe, bool disc, bool piano) =>
        disc ? ScratchTrack.Accent : piano ? (stripe % 2 == 0 ? Colors.AliceBlue : Sky) :
        stripe == 3 ? Pink : stripe == 1 ? Mint : Sky;

    public static void Receptor(CanvasItem canvas, float x, float w, float line, Color accent, bool down,
        double releaseAgeMs)
    {
        // A tap is bright on its first draw. Leave just a hint of colour on
        // release, so the next key-down is distinct even on very fast jacks.
        float fade = releaseAgeMs is >= 0 and < 60 ? 1 - (float)releaseAgeMs / 60 : 0;
        float light = down ? 1 : .28f * fade * fade;
        canvas.DrawRect(new(x + 4, line + 14, w - 8, 88), new Color(accent, .19f + .81f * light));
        canvas.DrawRect(new(x + 4, line + KeyBottom - 4, w - 8, 4), accent);
        canvas.DrawRect(new(x, line - 3, w, 6), Colors.White);
    }

    // Keep the centre above the line clear for the next note. A release
    // contracts towards the centre, a head opens towards the lane edges.
    public static void Hit(CanvasItem canvas, float x, float w, float line, Color accent, double ageMs, bool release)
    {
        float duration = release ? 78 : 105;
        if (!(ageMs >= 0 && ageMs < duration)) return;
        float t = 1 - (float)ageMs / duration;
        float energy = t * t;
        float width = (w - 8) * (release ? .55f + .45f * energy : 1 - .32f * energy);
        float left = x + (w - width) * .5f;
        float rise = (release ? 16 : 28) * (1.5f - .5f * energy);
        var edge = new Color(accent, .8f * energy);
        canvas.DrawRect(new(left, line - rise, 3, rise), edge);
        canvas.DrawRect(new(left + width - 3, line - rise, 3, rise), edge);
        canvas.DrawRect(new(left, line - 9, width, 23), new Color(accent, .55f * energy));
        canvas.DrawRect(new(left, line - 5, width, 13), new Color(Colors.White, t));
    }
}
