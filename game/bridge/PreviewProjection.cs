using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Delivered with one pattern. Audio restarts may replace the player while
// the transport still owns this difficulty's notes and scroll groups.
public partial class PreviewProjection : RefCounted
{
    internal PreviewScroll Scroll { get; init; } = null!;
    public int Keys => Scroll.Keys;
}
