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
    public void Key(int i, Sprite key, float x, float width, double time) =>
        textures.Draw(canvas, key, new(x - width / 2, Top(i), width, height[i] * scale), time);

    public void Light(int i, Sprite light, float x, float width, double time)
    {
        float h = textures.Aspect(light) * width * stage.LightScale;
        textures.Draw(canvas, light, new(x - width / 2, Top(i) - stage.LightOffset * scale - h, width, h),
            time, tint: new Color(mode.Lanes[i].LightColor));
    }

    public void Background(float x, float width, double time, bool plain)
    {
        float h = canvas.Size.Y;
        var rect = new Rect2(x, 0, width, h);
        var color = new Color(mode.Lanes[0].Color);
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

    public void Gauge(SkinGauge gauge, float origin, float width, float health, double time)
    {
        var basis = (gauge.Back ?? gauge.Fill)!;
        float unit = canvas.Size.Y / 480;
        float w = textures.LegacyWidth(basis) * gauge.Scale * unit;
        float h = textures.LegacyHeight(basis) * gauge.Scale * unit;
        float x = gauge.Top ? 0 : gauge.Left ? origin - w - 5 * unit : origin + width + 5 * unit;
        float y = gauge.Top ? 0 : canvas.Size.Y - h - 10 * unit;
        x += gauge.X * unit;
        y += gauge.Y * unit;
        if (gauge.Back is { } back) textures.Draw(canvas, back, new(x, y, w, h), time);
        if (gauge.Fill is not { } fill || health <= 0) return;
        float amount = Math.Min(health, 1);
        if (gauge.Vertical)
            textures.Draw(canvas, fill, new(x, y + h * (1 - amount), w, h * amount), time, start: 1 - amount);
        else textures.Draw(canvas, fill, new(x, y, w * amount, h), time, endX: amount);
    }
}
