using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Storyboards;

// An A5 event changes the binding for one physical channel. Bindings on other
// channels remain in force. The pattern may include real BMP00 images and blanks.
public sealed record BgaKeyAnimation(int FrameMs, int DurationMs, bool Loop, BgaCue[] Frames);
public readonly record struct BgaBinding(double At, int Lane, BgaKeyAnimation Animation);

internal sealed class BgaKeyMap
{
    private readonly BgaBinding[][] bindings = new BgaBinding[PlayChart.MaxLanes][];

    public BgaKeyMap(IEnumerable<BgaBinding> source)
    {
        foreach (var group in source.GroupBy(x => x.Lane))
            bindings[group.Key] = group.OrderBy(x => x.At).ToArray();
    }

    private BgaKeyMap() { }

    public BgaKeyMap Remap(int[] lanes)
    {
        var result = new BgaKeyMap();
        for (int i = 0; i < lanes.Length; i++) result.bindings[lanes[i]] = bindings[i];
        return result;
    }

    public BgaKeyAnimation? At(int lane, double time)
    {
        if (bindings[lane] is not { } track) return null;
        int low = 0, high = track.Length;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (track[mid].At <= time) low = mid + 1;
            else high = mid;
        }
        return low == 0 ? null : track[low - 1].Animation;
    }
}

// Owned by the presentation cursor. A new bound key wins even when the previous
// key is still held. A timed animation is independent of the eventual key-up.
internal sealed class BgaKeyPlayer(BgaKeyMap map)
{
    private BgaKeyAnimation? active;
    private double start;
    private int held, owner;

    public void Reset()
    {
        active = null;
        held = 0;
    }

    public void Change(double at, int mask)
    {
        int pressed = mask & ~held;
        held = mask;
        if (active is { DurationMs: 0 } && (mask & owner) == 0) active = null;
        while (pressed != 0)
        {
            int lane = System.Numerics.BitOperations.TrailingZeroCount((uint)pressed);
            pressed &= pressed - 1;
            if (map.At(lane, at) is not { } animation) continue;
            active = animation;
            owner = 1 << lane;
            start = at;
        }
    }

    public BgaCue? Frame(double ms)
    {
        if (active is not { } animation || ms < start) return null;
        double elapsed = ms - start;
        if (animation.DurationMs > 0 && elapsed >= animation.DurationMs) return null;
        double index = Math.Floor(elapsed / animation.FrameMs);
        int frame = (int)(animation.Loop ? index % animation.Frames.Length : Math.Min(index, animation.Frames.Length - 1));
        var cue = animation.Frames[frame];
        if (cue.Image < 0) return null;
        double at = start + (animation.Loop ? index : frame) * animation.FrameMs;
        return cue with { At = at, OriginMs = at };
    }
}
