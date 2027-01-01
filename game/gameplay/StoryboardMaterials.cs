using System;
using Godot;

namespace YokkoNeko.Gameplay;

// Both planes share sampling and blend state. BMS images keep their ordinary
// canvas materials. Only the osu! path needs the legacy mip selection.
internal sealed class StoryboardMaterials : IDisposable
{
    private readonly CanvasItemMaterial add = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
    private ShaderMaterial? normal, additive;
    private Window? byteTarget;
    public bool UseMipmaps { get; private set; }
    public bool FlipScanlines { get; private set; }

    public void Begin(Viewport viewport, bool osu)
    {
        if (!osu) return;
        UseMipmaps = true;
        normal ??= Create("blend_mix");
        additive ??= Create("blend_add");
        FlipScanlines = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        // The GL window normally uses a higher precision opaque buffer. The
        // alpha-capable buffer rounds to RGBA8 after each sprite, which matters
        // for dozens of overlapping low-alpha layers. OS opacity is unchanged.
        if (FlipScanlines && viewport is Window { TransparentBg: false } window)
        {
            byteTarget = window;
            window.TransparentBg = true;
        }
    }

    public Rid Material(bool blend) => UseMipmaps
        ? (blend ? additive! : normal!).GetRid()
        : blend ? add.GetRid() : default;

    public void End()
    {
        if (GodotObject.IsInstanceValid(byteTarget)) byteTarget.TransparentBg = false;
        byteTarget = null;
        UseMipmaps = FlipScanlines = false;
    }

    public void Dispose()
    {
        End();
        add.Dispose();
        normal?.Shader.Dispose();
        normal?.Dispose();
        additive?.Shader.Dispose();
        additive?.Dispose();
    }

    // The reference uses a -0.9 LOD bias and stops at the third reduced
    // level. Keep implicit hardware filtering below that threshold.
    private static ShaderMaterial Create(string blend) => new()
    {
        Shader = new Shader { Code = $$"""
            shader_type canvas_item;
            render_mode {{blend}}, unshaded;
            varying vec4 tint;
            void vertex() {
                tint = COLOR;
            }
            void fragment() {
                vec2 pixel = UV / TEXTURE_PIXEL_SIZE;
                vec2 dx = dFdx(pixel), dy = dFdy(pixel);
                float footprint = max(dot(dx, dx), dot(dy, dy));
                const float last_level = 3.0;
                const float bias = -0.9;
                COLOR = (footprint >= exp2(2.0 * (last_level - bias))
                    ? textureLod(TEXTURE, UV, last_level)
                    : texture(TEXTURE, UV, bias)) * tint;
            }
            """ }
    };
}
