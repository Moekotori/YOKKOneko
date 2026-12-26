using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Preview a draft in the picker without creating a round or opening audio.
public partial class OffsetPreview : RefCounted
{
    public int Total(int global, int song, int stable) => RoundPlan.TotalOffset(global, song, stable);
}
