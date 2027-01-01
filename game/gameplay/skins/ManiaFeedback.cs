using System;
using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// All animation ages are derived from the round clock. Keep the outgoing
// string for a broken combo without formatting numbers in the drawing loop.
internal sealed class ManiaFeedback
{
    private string broken = "";
    private double change = double.NegativeInfinity;

    public void Update(PlayFrame play, bool reset, int previous, string digits)
    {
        if (reset)
        {
            broken = "";
            change = double.NegativeInfinity;
        }
        else if (previous != play.Result.Combo)
        {
            broken = play.Result.Combo == 0 && previous > 0 ? digits : "";
            change = play.LastHitMs;
        }
    }

    public (string Text, Color Tint, float Zoom) Combo(PlayFrame play, SkinHud hud, string digits)
    {
        double age = play.JudgementTimeMs - change;
        if (digits.Length == 0 && age is >= 0 and < 200)
        {
            float t = (float)age / 200;
            var color = new Color(hud.ManiaCombo?.Break ?? 0xff0000ff);
            color.A *= .85f * (1 - t);
            return (broken, color, 1 + .55f * t);
        }
        var tint = Colors.White;
        for (int i = 0; i < play.Chart.Keys; i++)
            if (play.Lane(i).Sustaining)
            {
                tint = new Color(hud.ManiaCombo?.Hold ?? 0xffbf33ff);
                break;
            }
        float pulse = age is >= 0 and < 160 ? 1 - (float)age / 160 : 0;
        return (digits, tint, 1 + .14f * pulse * pulse);
    }

    public static float Rating(ref Rect2 box, double seconds, bool miss)
    {
        float t = (float)seconds;
        float attack = Math.Clamp(1 - t / .09f, 0, 1);
        float opacity = Math.Clamp(((miss ? .42f : .28f) - t) / .09f, 0, 1);
        var size = box.Size * (1 + (miss ? .2f : .1f) * attack - .14f * (1 - opacity));
        box = new(box.GetCenter() - size / 2, size);
        return opacity;
    }

    public static double BurstFrame(Sprite image, int milestone, bool random)
    {
        // A milestone always resolves to the same picture across frames and replay seeks.
        uint index = (uint)(milestone - 1);
        if (random) index = unchecked((index + 1) * 2654435761u) >> 8;
        return (index % image.Frames.Length + .5) / (image.Fps > 0 ? image.Fps : 8);
    }
}
