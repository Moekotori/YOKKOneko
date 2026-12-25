using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using YokkoNeko.Bridge;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Gameplay;

// Two clipped planes share one evaluation. The front plane is the field's
// first child, above the notes but below the HUD and pause controls.
public partial class StoryboardCanvas : Control
{
    [Export] public Control Front { get; set; } = null!;
    [Export] public StoryboardMovie Movie { get; set; } = null!;
    private PlayBridge? bridge;
    private readonly Batches back = new(), front = new();
    private readonly CanvasItemMaterial additive = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
    private readonly record struct Texture(ImageTexture Resource, Rid Id, Vector2 Size, bool Borrowed = false);
    private Texture[] textures = [];
    private Vector2 viewport;
    private float unit;
    private bool available;
    public int Drawn { get; private set; }

    public override void _Ready() => SetProcess(false);

    internal void Upload(Image?[] decoded, Storyboard? board, SkinTextures? skin, string[]? names)
    {
        ClearBoard();
        if (board == null) return;
        var sprites = board.UseSkinSprites && names != null ? skin?.StorySprites(names) : null;
        textures = new Texture[decoded.Length];
        for (int i = 0; i < decoded.Length; i++)
        {
            if (sprites != null && sprites.TryGetValue(board.Images[i], out var sprite))
            {
                textures[i] = new(sprite.Image, sprite.Image.GetRid(), sprite.Image.GetSize() * sprite.Scale, true);
                available = true;
                continue;
            }
            if (decoded[i] is not { } image) continue;
            var texture = ImageTexture.CreateFromImage(image);
            if (texture == null) continue;
            var size = texture.GetSize();
            if (board.FitToStage) size *= Mathf.Min(640f / size.X, 480f / size.Y);
            textures[i] = new(texture, texture.GetRid(), size);
            available = true;
        }
    }

    public bool ReplacesArt() => bridge?.Live?.Storyboard?.Board.BackgroundImage is >= 0 and var id
        && id < textures.Length && textures[id].Resource != null;

    public bool Activate(PlayBridge source, float dim)
    {
        bridge = source;
        bool show = (available || source.Video != null) && source.Live?.Storyboard != null;
        Visible = Front.Visible = show;
        SetProcess(show);
        if (show)
        {
            Front.SelfModulate = Colors.White;
            Front.Modulate = new Color(1, 1, 1, source.Live!.Mods.IsCinema ? 1 : 1 - dim);
            viewport = default;
            _Process(0);
        }
        return show;
    }

    public override void _Process(double delta)
    {
        if (bridge?.Live is not { Storyboard: { } player } play) return;
        if (player.Board.Video is { } video && bridge.Video is { } source)
            Movie.DrawAt(source, play.DisplayTimeMs - video.StartMs);
        if (!available) return;
        var area = GetParent<Control>().Size;
        if (area != viewport)
        {
            viewport = area;
            unit = area.Y / 480;
            float width = player.Board.Widescreen ? 480 * 16f / 9 : 640;
            Size = Front.Size = new(width * unit, area.Y);
            Position = Front.Position = new((area.X - Size.X) * .5f, 0);
        }
        var frames = player.Frame(play.DisplayTimeMs);
        back.Begin();
        front.Begin();
        Drawn = 0;
        var clip = new Rect2(Vector2.Zero, Size);
        float left = clip.Size.X * .5f - 320 * unit;
        foreach (ref readonly var frame in frames)
        {
            ref readonly var texture = ref textures[frame.Image];
            if (texture.Resource == null) continue;
            var pose = frame.Pose;
            var scale = new Vector2(pose.Scale.X, pose.Scale.Y) * unit;
            var position = new Vector2(left + pose.Position.X * unit, pose.Position.Y * unit);
            var origin = new Vector2(scale.X < 0 ? 1 - frame.Origin.X : frame.Origin.X,
                scale.Y < 0 ? 1 - frame.Origin.Y : frame.Origin.Y);
            var rect = new Rect2(-origin * texture.Size, texture.Size);
            var transform = new Transform2D(pose.Rotation, scale, 0, position);
            if (!(transform * rect).Intersects(clip)) continue;
            var tint = new Color(pose.Colour.X, pose.Colour.Y, pose.Colour.Z, pose.Alpha);
            bool overlay = frame.Layer == StoryLayer.Overlay;
            var batch = (overlay ? front : back).Use(overlay ? Front : this, pose.Additive, additive);
            RenderingServer.CanvasItemAddSetTransform(batch, transform);
            RenderingServer.CanvasItemAddTextureRect(batch, rect, texture.Id, false, tint);
            Drawn++;
        }
    }

    public void ClearBoard()
    {
        SetProcess(false);
        Hide();
        if (IsInstanceValid(Front)) Front.Hide();
        if (IsInstanceValid(Movie)) Movie.ClearMovie();
        bridge = null;
        back.Clear();
        front.Clear();
        foreach (var texture in textures)
            if (!texture.Borrowed) texture.Resource?.Dispose();
        textures = [];
        available = false;
        Drawn = 0;
    }

    public override void _ExitTree()
    {
        ClearBoard();
        additive.Dispose();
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

        public Rid Use(Control parent, bool add, CanvasItemMaterial material)
        {
            if (used != 0 && blend == add) return items[used - 1];
            if (used == items.Count)
            {
                var next = RenderingServer.CanvasItemCreate();
                RenderingServer.CanvasItemSetParent(next, parent.GetCanvasItem());
                RenderingServer.CanvasItemSetDrawIndex(next, used);
                items.Add(next);
            }
            blend = add;
            var item = items[used++];
            RenderingServer.CanvasItemSetMaterial(item, add ? material.GetRid() : default);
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

// Image decoding runs on the same background job as beatmap preparation.
// Upload and all operations involving the scene tree stay on the main thread.
internal sealed class StoryboardImages : IDisposable
{
    public Image?[] Images { get; private set; } = [];

    public void Decode(byte[]?[] source, CancellationToken token)
    {
        Images = new Image?[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            if (source[i] is not { Length: > 0 } data) continue;
            source[i] = null;
            var image = new Image();
            var status = RasterImage.Decode(image, data);
            if (status == Error.Ok && !image.IsEmpty()) Images[i] = image;
            else image.Dispose();
        }
    }

    public void Dispose()
    {
        foreach (var image in Images) image?.Dispose();
        Images = [];
    }
}
