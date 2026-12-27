using System;
using System.Numerics;
using Godot;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Runtime.Play;
using Vector2 = Godot.Vector2;

namespace YokkoNeko.Gameplay;

// Fixed planes keep stills and movies in the same stacking order. A borrowed
// atlas region costs no extra sheet texture, even on charts with thousands of cuts.
internal sealed class BgaRenderer : IDisposable
{
    private readonly ColorRect background;
    private readonly BgaTextures images;
    private readonly Surface[] planes;
    private Rect2 area;
    private int visible;
    private readonly Shader shader = new() { Code = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform bool bgrx;
        uniform vec4 key;
        uniform vec3 levels;
        varying vec4 tint;
        void vertex() { tint = COLOR; }
        void fragment() {
            vec4 texel = texture(TEXTURE, UV);
            if (bgrx) texel = vec4(texel.bgr, 1.0);
            if (key.a > 0.0 && all(lessThan(abs(texel.rgb - key.rgb), vec3(0.5 / 255.0))))
                texel.a = 0.0;
            if (levels.r > 0.0) texel.rgb = floor(texel.rgb * levels + 0.5) / levels;
            COLOR = tint * texel;
        }
        """ };

    public BgaRenderer(ColorRect background, StoryboardMovie[] nodes, BgaTextures images)
    {
        this.background = background;
        this.images = images;
        planes = Array.ConvertAll(nodes, node => new Surface(node, shader));
    }

    public int Draw(StoryboardPlayer player, double ms, VideoTracks? tracks, Rect2 bounds, bool floating)
    {
        int active = 0;
        Rect2 matte = default;
        foreach (ref readonly var cue in player.DrawBga(ms))
        {
            if (cue.Image == BgaCue.Black) { matte = bounds; continue; }
            if (cue.Opacity == 0) continue;
            var plane = planes[(int)cue.Plane];
            bool replace = cue.Plane == BgaPlane.Poor && !player.Board.Bga!.OverlayPoor;
            // Overlays share the base canvas. A replacement POOR starts a
            // new canvas unless a persistent VIDEOFILE still sits underneath.
            const int underlay = 1 << (int)BgaPlane.Underlay;
            bool newCanvas = !matte.HasArea() || replace && (active & underlay) == 0;
            var slot = newCanvas ? bounds : matte;
            if (!plane.Prepare(cue, slot, images, tracks?[cue.Plane], ms, player.LastMiss)) continue;
            if (replace) active &= underlay;
            if (newCanvas && (replace || cue.Plane is BgaPlane.Base or BgaPlane.Underlay))
                matte = floating ? plane.Canvas : bounds;
            active |= 1 << (int)cue.Plane;
        }
        bool black = matte.HasArea();
        if (black && area != matte)
        {
            area = matte;
            background.Position = matte.Position;
            background.Size = matte.Size;
        }
        if (background.Visible != black) background.Visible = black;
        SetVisiblePlanes(active);
        return BitOperations.PopCount((uint)active);
    }

    public void Hide()
    {
        background.Hide();
        SetVisiblePlanes(0);
    }

    private void SetVisiblePlanes(int active)
    {
        int changes = active ^ visible;
        for (int i = 0; changes != 0; i++, changes >>= 1)
            if ((changes & 1) != 0) planes[i].View.Visible = (active & (1 << i)) != 0;
        visible = active;
    }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(background)) background.Hide();
        foreach (var plane in planes) plane.Dispose();
        images.Dispose();
        shader.Dispose();
    }

    private sealed class Surface : IDisposable
    {
        public StoryboardMovie View { get; }
        public Rect2 Canvas { get; private set; }
        private readonly ShaderMaterial material;
        private AtlasTexture? crop;
        private Texture2D? texture;
        private BgaCue last;
        private Rect2 area;
        private Vector2 original, viewSize;
        private bool inverted;

        public Surface(StoryboardMovie view, Shader shader)
        {
            View = view;
            View.Material = material = new() { Shader = shader };
        }

        public bool Prepare(in BgaCue cue, Rect2 bounds, BgaTextures images, VideoSequence? video,
            double ms, double miss)
        {
            Texture2D? source;
            Vector2 pixels;
            bool flipped = false;
            if (cue.Image == BgaCue.Movie)
            {
                if (video == null) return false;
                source = View.Sample(video, ms, cue.Plane == BgaPlane.Poor ? miss : null, out pixels, out flipped);
                if (source == null) return false;
            }
            else
            {
                source = images.At(cue, ms, miss);
                if (source == null) return false;
                pixels = source.GetSize();
            }
            var size = View.Size;
            if (!bounds.HasArea() || size.X <= 0 || size.Y <= 0 || pixels.X <= 0 || pixels.Y <= 0) return false;
            if (source == texture && pixels == original && bounds == area && size == viewSize &&
                cue == last && inverted == flipped) return true;

            float fit = Mathf.Min(bounds.Size.X / pixels.X, bounds.Size.Y / pixels.Y);
            Vector2 extent = pixels * fit, at = bounds.GetCenter() - extent * .5f;
            Texture2D displayed = source;
            if (cue.Region is { } region)
            {
                var clipped = region.Clip((int)pixels.X, (int)pixels.Y);
                if (clipped.Width == 0) return false;
                // A cutout occupies part of a 256-square canvas. Never fit
                // just the patch or the image jumps between animation cells.
                float side = Mathf.Min(bounds.Size.X, bounds.Size.Y);
                float unit = side / BgaRegion.Canvas;
                Canvas = new(bounds.GetCenter() - Vector2.One * (side / 2), Vector2.One * side);
                at = Canvas.Position + new Vector2(clipped.Left, clipped.Top) * unit;
                extent = new Vector2(clipped.Width, clipped.Height) * unit;
                var scale = source.GetSize() / pixels;
                float y = flipped ? pixels.Y - clipped.Y - clipped.Height : clipped.Y;
                crop ??= new() { FilterClip = true };
                crop.Atlas = source;
                crop.Region = new(new Vector2(clipped.X, y) * scale, new Vector2(clipped.Width, clipped.Height) * scale);
                displayed = crop;
            }
            else Canvas = new(at, extent);
            if (texture == null || (cue.Image == BgaCue.Movie) != (last.Image == BgaCue.Movie))
                material.SetShaderParameter("bgrx", cue.Image == BgaCue.Movie);
            if (texture == null || cue.ColourDepth != last.ColourDepth)
                material.SetShaderParameter("levels", cue.ColourDepth switch
                {
                    8 => new Godot.Vector3(7, 7, 3), 15 => new Godot.Vector3(31, 31, 31),
                    16 => new Godot.Vector3(31, 63, 31), _ => Godot.Vector3.Zero
                });
            if (texture == null || cue.ColourKey != last.ColourKey)
                material.SetShaderParameter("key", cue.ColourKey is int key
                    ? new Color((key >> 16) / 255f, ((key >> 8) & 255) / 255f, (key & 255) / 255f)
                    : new Color(0, 0, 0, 0));
            View.Texture = displayed;
            View.FlipV = inverted = flipped;
            View.Position = at;
            View.Scale = extent / size;
            View.SelfModulate = new(1, 1, 1, cue.Opacity / 255f);
            texture = source;
            original = pixels;
            viewSize = size;
            area = bounds;
            last = cue;
            return true;
        }

        public void Dispose()
        {
            if (GodotObject.IsInstanceValid(View)) View.ClearMovie();
            crop?.Dispose();
            material.Dispose();
        }
    }
}
