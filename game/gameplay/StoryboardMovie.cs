using Godot;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// The audio timeline selects a decoded frame. Upload each frame only once,
// even if the field is drawing at a much higher refresh rate.
public partial class StoryboardMovie : TextureRect
{
    [Export] public ShaderMaterial? AdditiveMaterial { get; set; }
    private Material? normalMaterial;
    private Image? image;
    private ImageTexture? surface;
    private Vector2 pixels;
    private bool bottomUp;
    private double durationMs;
    private bool additive;

    public override void _Ready() => normalMaterial = Material;

    internal void DrawAt(VideoSequence source, StoryboardPlayer player, double timeMs, Rect2 bounds)
    {
        if (!source.Present(timeMs, out var update))
        {
            Hide();
            return;
        }
        if (update is { } frame) Upload(frame);
        if (surface == null) return;
        ref readonly var clip = ref source.Current;
        var pose = player.VideoPose(clip, timeMs, durationMs);
        var area = Size;
        Visible = pose.Alpha > 0 && pose.Scale.X != 0 && pose.Scale.Y != 0 && area.X > 0 && area.Y > 0;
        if (!Visible) return;
        // S specifies an absolute multiple of the original video resolution.
        // Otherwise fill the viewport, keeping the uncropped pixels for pans.
        bool framed = bounds.HasArea();
        float unit = (framed ? bounds.Size.Y : area.Y) / 480;
        float fit = framed ? Mathf.Min(bounds.Size.X / pixels.X, bounds.Size.Y / pixels.Y) :
            clip.AbsoluteSize ? unit : Mathf.Max(area.X / pixels.X, area.Y / pixels.Y);
        PivotOffset = area * .5f;
        Position = new Vector2(pose.Position.X, pose.Position.Y) * unit;
        if (framed) Position += bounds.GetCenter() - PivotOffset;
        Scale = pixels * fit / area * new Vector2(pose.Scale.X, pose.Scale.Y);
        Rotation = pose.Rotation;
        SelfModulate = new Color(pose.Colour.X, pose.Colour.Y, pose.Colour.Z, pose.Alpha);
        if (additive != pose.Additive)
        {
            additive = pose.Additive;
            Material = additive ? AdditiveMaterial : normalMaterial;
        }
    }

    internal ImageTexture? Sample(VideoSequence source, double ms, double? triggeredAt,
        out Vector2 original, out bool flipped)
    {
        bool present = source.Present(ms, out var update, triggeredAt);
        if (present && update is { } next) Upload(next);
        original = pixels;
        flipped = bottomUp;
        return present ? surface : null;
    }

    private void Upload(in VideoFrame frame)
    {
        pixels = new(frame.SourceWidth, frame.SourceHeight);
        durationMs = frame.ClipDurationMs;
        FlipV = bottomUp = frame.BottomUp;
        image ??= new Image();
        image.SetData(frame.Width, frame.Height, false, Image.Format.Rgba8, frame.Pixels);
        if (surface == null) Texture = surface = ImageTexture.CreateFromImage(image);
        else if (surface.GetWidth() != frame.Width || surface.GetHeight() != frame.Height)
            surface.SetImage(image);
        else surface.Update(image);
    }

    public void ClearMovie()
    {
        Hide();
        Position = PivotOffset = Vector2.Zero;
        Scale = Vector2.One;
        Rotation = 0;
        SelfModulate = Colors.White;
        Material = normalMaterial;
        FlipV = bottomUp = false;
        additive = false;
        Texture = null;
        surface?.Dispose();
        surface = null;
        image?.Dispose();
        image = null;
    }

    public override void _ExitTree() => ClearMovie();
}
