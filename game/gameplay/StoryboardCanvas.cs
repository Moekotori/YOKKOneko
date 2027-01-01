using System;
using System.Collections.Generic;
using Godot;
using YokkoNeko.Bridge;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Gameplay;

// Two clipped planes share one evaluation. The front plane is the field's
// first child, above the notes but below the HUD and pause controls.
public partial class StoryboardCanvas : Control
{
    [Export] public Control Front { get; set; } = null!;
    [Export] public TextureRect Art { get; set; } = null!;
    [Export] public StoryboardMovie Movie { get; set; } = null!;
    [Export] public StoryboardMovie LayerMovie { get; set; } = null!;
    [Export] public StoryboardMovie Underlay { get; set; } = null!;
    [Export] public StoryboardMovie Layer2Movie { get; set; } = null!;
    [Export] public StoryboardMovie KeyAnimation { get; set; } = null!;
    [Export] public StoryboardMovie PoorMovie { get; set; } = null!;
    [Export] public ColorRect BgaBackdrop { get; set; } = null!;
    private BgaRenderer? bga;
    private PlayBridge? bridge;
    private PlayField? field;
    private Rect2 frame;
    private bool floatingBga;
    private readonly Batches back = new(), front = new();
    private readonly StoryboardMaterials materials = new();
    private readonly record struct Texture(ImageTexture Resource, Rid Id, Vector2 Size);
    private Texture[] textures = [];
    private Texture[] originals = [];
    private Vector2 viewport;
    private float unit;
    private bool available, hasChartArt, fullyDimmed;
    public int Drawn { get; private set; }
    public bool InsetBga { get; private set; }

    public override void _Ready()
    {
        SetProcess(false);
        BgaBackdrop.Draw += DrawBgaTrim;
    }

    private void DrawBgaTrim()
    {
        if (floatingBga) field?.DrawBgaTrim(BgaBackdrop);
    }

    internal void Upload(StoryboardImages source, Storyboard? board, SkinTextures? skin, string[]? names)
    {
        ClearBoard();
        if (board == null) return;
        var decoded = source.Images;
        originals = new Texture[decoded.Length];
        for (int i = 0; i < decoded.Length; i++)
        {
            if (decoded[i] is not { } image) continue;
            var texture = ImageTexture.CreateFromImage(image);
            if (texture == null) continue;
            originals[i] = new(texture, texture.GetRid(), texture.GetSize());
        }
        if (board.Bga != null)
            bga = new(BgaBackdrop, [Underlay, Movie, LayerMovie, Layer2Movie, KeyAnimation, PoorMovie],
                new BgaTextures(Array.ConvertAll(originals, t => t.Resource), source));
        BindSkin(board, skin, names);
        if (available) materials.Begin(GetViewport(), !board.FitToStage);
    }

    // Skin textures are borrowed. The map's own images must survive a mid-song change.
    internal void BindSkin(Storyboard? board, SkinTextures? skin, string[]? names)
    {
        back.Begin();
        front.Begin();
        textures = originals;
        if (board is { UseSkinSprites: true } && names != null && skin != null)
        {
            var sprites = skin.StorySprites(names);
            textures = (Texture[])originals.Clone();
            for (int i = 0; i < textures.Length; i++)
                if (sprites.TryGetValue(board.Images[i], out var sprite))
                    textures[i] = new(sprite.Image, sprite.Image.GetRid(), sprite.Image.GetSize() * sprite.Scale);
        }
        available = Array.Exists(textures, texture => texture.Resource != null);
    }

    public bool ReplacesArt() => bridge?.Live?.Storyboard?.Board.BackgroundImage is >= 0 and var id
        && id < textures.Length && textures[id].Resource != null;

    public bool Activate(PlayBridge source, float dim, PlayField target)
    {
        bridge = source;
        if (field != target)
        {
            if (field != null) field.Resized -= LayoutBackground;
            field = target;
            field.Resized += LayoutBackground;
        }
        var player = source.Live?.Storyboard;
        fullyDimmed = dim >= 1;
        bool show = !fullyDimmed && player != null &&
            (available || source.Videos != null || player.Board.BackgroundOffset != default);
        Visible = Front.Visible = show;
        LayoutBackground();
        SetProcess(show || player?.HasSignals == true);
        if (!show)
        {
            // Movies and BGA planes are siblings, outside the clipped sprite canvas.
            if (bga != null) bga.Hide();
            else Movie.Hide();
            Drawn = 0;
            return false;
        }
        Front.SelfModulate = Colors.White;
        Front.Modulate = new Color(1, 1, 1, 1 - dim);
        _Process(0);
        return true;
    }

    private void LayoutBackground()
    {
        viewport = default;
        var next = bridge?.Live?.Mods.IsCinema == false ? field!.BackgroundFrame : default;
        if (next.HasArea())
        {
            Art.Position = next.Position;
            Art.Size = next.Size;
        }
        else if (frame.HasArea()) Art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // A centred BMS deck reserves the side window for actual BGA layers.
        // Static artwork stays full bleed, including charts without any BGA.
        var inset = Visible && bridge?.Live is { Mods.IsCinema: false, Storyboard.Board.FitToStage: true }
            ? field!.BgaFrame : default;
        InsetBga = inset.HasArea();
        // A floating picture has no physical monitor to mask. Its matte
        // follows the current media, leaving the surrounding artwork visible.
        floatingBga = InsetBga && !next.HasArea();
        BgaBackdrop.QueueRedraw();
        frame = InsetBga ? inset : next;
        UpdateLaneBackdrop();
    }

    // The full-size cover can arrive after activation, even with no storyboard.
    public void SetChartArt(bool loaded)
    {
        hasChartArt = loaded;
        UpdateLaneBackdrop();
    }

    private void UpdateLaneBackdrop()
    {
        field?.ShowLaneBackdrop(!fullyDimmed && !frame.HasArea() && bridge?.Live?.Mods.IsCinema == false
            && (hasChartArt || (Visible && (available || bridge.Videos != null))));
    }

    public override void _Process(double delta)
    {
        if (bridge?.Live is not { Storyboard: { } player } play) return;
        if (Visible) RenderAt(player, play.DisplayTimeMs);
        else player.AdvancePublished(play.DisplayTimeMs);
    }

    internal void RenderAt(StoryboardPlayer player, double timeMs)
    {
        var area = frame.HasArea() ? frame.Size : GetParent<Control>().Size;
        if (bga != null)
        {
            Drawn = bga.Draw(player, timeMs, bridge?.Videos, new(frame.Position, area), floatingBga);
            return;
        }
        if (area != viewport)
        {
            viewport = area;
            unit = area.Y / 480;
            float width = player.Board.Widescreen ? 480 * 16f / 9 : 640;
            Size = Front.Size = new(width * unit, area.Y);
            Position = frame.Position + new Vector2((area.X - Size.X) * .5f, 0);
            // The field can be inset for a safe area. Both planes still
            // share the same storyboard coordinate origin.
            Front.GlobalPosition = GlobalPosition;
            var offset = player.Board.BackgroundOffset;
            if (!InsetBga) Art.Position = frame.Position + new Vector2(offset.X, offset.Y) * unit;
        }
        var frames = player.DrawPublished(timeMs);
        if (bridge?.Videos?[BgaPlane.Base] is { } source) Movie.DrawAt(source, player, timeMs, frame);
        if (!available) return;
        back.Begin();
        front.Begin();
        Drawn = 0;
        var clip = new Rect2(Vector2.Zero, Size);
        float left = clip.Size.X * .5f - 320 * unit;
        // OpenGL renders Godot's canvas upside down relative to osu!'s
        // backbuffer. Resolve exact half-pixel Y edges on the same scanline.
        var screen = materials.FlipScanlines
            ? GetViewport().GetFinalTransform() * GetGlobalTransformWithCanvas()
            : default;
        float pixels = screen.Y.Y;
        foreach (ref readonly var frame in frames)
        {
            ref readonly var texture = ref textures[frame.Image];
            if (texture.Resource == null) continue;
            var pose = frame.Pose;
            var scale = new Vector2(pose.Scale.X, pose.Scale.Y) * unit;
            var position = new Vector2(left + pose.Position.X * unit, pose.Position.Y * unit);

            var origin = new Vector2(pose.ReverseOriginX ? 1 - frame.Origin.X : frame.Origin.X,
                pose.ReverseOriginY ? 1 - frame.Origin.Y : frame.Origin.Y);
            var rect = new Rect2(-origin * texture.Size, texture.Size);
            if (pixels > 0 && pose.Rotation == 0)
            {
                float top = (position.Y + rect.Position.Y * scale.Y) * pixels + screen.Origin.Y;
                float bottom = (position.Y + rect.End.Y * scale.Y) * pixels + screen.Origin.Y;
                if (HalfPixel(top) || HalfPixel(bottom)) position.Y += 1f / (256 * pixels);
            }
            var transform = new Transform2D(pose.Rotation, scale, 0, position);
            if (!(transform * rect).Intersects(clip)) continue;
            var tint = new Color(pose.Colour.X, pose.Colour.Y, pose.Colour.Z, pose.Alpha);
            bool overlay = frame.Layer == StoryLayer.Overlay;
            var batch = (overlay ? front : back).Use(overlay ? Front : this, pose.Additive, materials);
            RenderingServer.CanvasItemAddSetTransform(batch, transform);
            RenderingServer.CanvasItemAddTextureRect(batch, rect, texture.Id, false, tint);
            Drawn++;
        }
    }

    private static bool HalfPixel(float y) => MathF.Abs(y - MathF.Floor(y) - .5f) < 1f / 512;

    public void ClearBoard()
    {
        materials.End();
        SetProcess(false);
        Hide();
        if (IsInstanceValid(field))
        {
            field!.Resized -= LayoutBackground;
            field.ShowLaneBackdrop(false);
        }
        field = null;
        if (IsInstanceValid(Art))
        {
            if (frame.HasArea()) Art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            else Art.Position = Vector2.Zero;
        }
        frame = default;
        InsetBga = floatingBga = false;
        if (IsInstanceValid(Front)) Front.Hide();
        if (bga != null) bga.Dispose();
        else if (IsInstanceValid(Movie)) Movie.ClearMovie();
        bga = null;
        bridge = null;
        back.Clear();
        front.Clear();
        foreach (var texture in originals) texture.Resource?.Dispose();
        textures = originals = [];
        available = false;
        Drawn = 0;
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(BgaBackdrop)) BgaBackdrop.Draw -= DrawBgaTrim;
        ClearBoard();
        materials.Dispose();
    }

    // Keep normal and additive commands in their original draw order. Allocate
    // one canvas item per consecutive blend run, never one node per sprite.
    private sealed class Batches
    {
        private readonly List<Rid> items = [];
        private int used;
        private bool blend;

        public void Begin()
        {
            for (int i = 0; i < used; i++) RenderingServer.CanvasItemClear(items[i]);
            used = 0;
        }

        public Rid Use(Control parent, bool add, StoryboardMaterials materials)
        {
            if (used != 0 && blend == add) return items[used - 1];
            if (used == items.Count)
            {
                var next = RenderingServer.CanvasItemCreate();
                RenderingServer.CanvasItemSetParent(next, parent.GetCanvasItem());
                if (materials.UseMipmaps)
                    RenderingServer.CanvasItemSetDefaultTextureFilter(next, RenderingServer.CanvasItemTextureFilter.LinearWithMipmaps);
                RenderingServer.CanvasItemSetDrawIndex(next, used);
                items.Add(next);
            }
            blend = add;
            var item = items[used++];
            RenderingServer.CanvasItemSetMaterial(item, materials.Material(add));
            return item;
        }

        public void Clear()
        {
            foreach (var item in items) RenderingServer.FreeRid(item);
            items.Clear();
            used = 0;
        }
    }
}
