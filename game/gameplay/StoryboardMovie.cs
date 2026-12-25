using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// The audio timeline selects a decoded frame. Upload each frame only once,
// even if the field is drawing at a much higher refresh rate.
public partial class StoryboardMovie : TextureRect
{
    private Image? image;
    private ImageTexture? surface;
    public void DrawAt(VideoFrames source, double timeMs)
    {
        Visible = source.Present(timeMs, out var update);
        if (!Visible || update is not { } frame) return;
        FlipV = frame.BottomUp;
        image ??= new Image();
        image.SetData(frame.Width, frame.Height, false, Image.Format.Rgba8, frame.Pixels);
        if (surface == null) Texture = surface = ImageTexture.CreateFromImage(image);
        else surface.Update(image);
    }

    public void ClearMovie()
    {
        Hide();
        Texture = null;
        surface?.Dispose();
        surface = null;
        image?.Dispose();
        image = null;
    }

    public override void _ExitTree() => ClearMovie();
}
