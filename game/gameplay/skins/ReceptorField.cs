using System;
using Godot;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Gameplay;

// The key top and note bottom have independent offsets. Cache each lane's
// unpressed aspect so changes in the pressed image never move the hit edge.
internal sealed class ReceptorField
{
    private readonly Control canvas;
    private readonly SkinTextures textures;
    private readonly SkinMode mode;
    private readonly ReceptorStage stage;
    private readonly float[] height, edge;
    private float scale;

    public ReceptorField(Control canvas, SkinTextures textures, SkinMode mode)
    {
        this.canvas = canvas;
        this.textures = textures;
        this.mode = mode;
        stage = mode.Stage!;
        height = new float[mode.Keys];
        edge = new float[mode.Keys];
        for (int i = 0; i < height.Length; i++)
            if (mode.Lanes[i].Key is { } key)
                height[i] = mode.Lanes[i].Width * textures.Aspect(key);
    }

    public void Layout(float unit, float shift)
    {
        scale = unit;
        float h = canvas.Size.Y;
        for (int i = 0; i < edge.Length; i++)
        {
            float y = height[i] > 0 ? h + (stage.HitOffset - stage.ReceptorInset - height[i]) * scale
                : h * mode.HitPosition / 480;
            edge[i] = Math.Clamp(y + shift * h / 480, h * .05f, h);
        }
    }

    public float Edge(int i) => edge[i];
    private float Top(int i) => edge[i] - stage.HitOffset * scale;
    public Rect2 KeyBounds(int i, float x, float width) =>
        new(x - width / 2, Top(i), width, height[i] * scale);

    public void Light(int i, Sprite light, float x, float width, double time)
    {
        float h = textures.Aspect(light) * width * stage.LightScale;
        textures.Draw(canvas, light, new(x - width / 2, Top(i) - stage.LightOffset * scale - h, width, h),
            time, tint: new Color(mode.Lanes[i].LightColor));
    }

    public void Background(float x, float width, double time, bool plain, float laneOpacity)
    {
        float h = canvas.Size.Y;
        var rect = new Rect2(x, 0, width, h);
        var color = new Color(mode.Lanes[0].Color);
        color.A *= laneOpacity;
        if (stage.Mask is { } mask)
        {
            float size = Math.Max(width * textures.Aspect(mask), h);
            float crop = (1 - h / size) * .5f;
            textures.Draw(canvas, mask, rect, time, start: crop, end: 1 - crop, tint: new Color(Colors.White, color.A));
        }
        else canvas.DrawRect(rect, color);
        if (plain) return;
        if (mode.Left is { } left)
        {
            float w = h / textures.Aspect(left);
            textures.Draw(canvas, left, new(x - w, 0, w, h), time);
        }
        if (mode.Right is { } right)
            textures.Draw(canvas, right, new(x + width, 0, h / textures.Aspect(right), h), time);
    }
}
