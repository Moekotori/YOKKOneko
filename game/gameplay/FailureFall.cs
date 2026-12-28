using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Re-project only the visible notes from the last published frame. A note's
// trajectory depends on its lane and index, never on the draw rate.
internal sealed class FailureFall(PlayFrame frame)
{
    public PlayFrame Frame { get; } = frame;
    private float progress;

    public void Present(Control field, float t)
    {
        progress = t;
        float pull = 1 - Mathf.Pow(1 - t, 3);
        field.PivotOffset = field.Size * .5f;
        field.Scale = Vector2.One * (1 - .16f * pull);
        field.Rotation = Mathf.DegToRad(1.55f * pull);
        field.Modulate = Colors.White.Lerp(new Color(.48f, .41f, .46f), pull);
    }

    public (float Shift, float Angle) Drop(int lane, int index, float height, bool reverse,
        ref NotePlacement path)
    {
        uint seed = unchecked((uint)(lane * 73856093 ^ index * 19349663) * 2654435761u);
        float side = (seed >> 8 & 255) / 127.5f - 1;
        float weight = (seed >> 16 & 255) / 255f;
        float t = progress;
        float distance = height * t * (.1f + (.85f + .75f * weight) * t) * (reverse ? 1 : -1);
        path = new(path.Head + distance, path.Tail + distance, path.Min + distance,
            path.Max + distance, path.FlipTail);
        return (height * .23f * side * t, side * 85 * t);
    }
}
