using System;
using System.Collections.Generic;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Engine-side holds include additional keyboard bindings and mouse buttons.
// RoundDriver already combines these edges with raw keyboard holds per lane.
internal sealed class LaneBindings
{
    private readonly Dictionary<int, (int Lane, int Slot, bool RawCandidate)> map = new();
    private readonly bool[] held;
    private readonly int[] counts;
    internal int[] ProbeKeys { get; }

    public LaneBindings(int[] keys, AlternateKey center, int[] extra)
    {
        counts = new int[keys.Length];
        ProbeKeys = (int[])keys.Clone();
        for (int i = 0; i < keys.Length; i++) map.TryAdd(keys[i], (i, map.Count, true));
        if (center.Code != 0) map.TryAdd(center.Code, (center.Lane, map.Count, true));
        for (int i = 0; i + 1 < extra.Length; i += 2)
        {
            int lane = extra[i];
            if ((uint)lane >= counts.Length) continue;
            map.TryAdd(extra[i + 1], (lane, map.Count, false));
            // The diagnostic probe accepts one source per lane.
            ProbeKeys[lane] = 0;
        }
        held = new bool[map.Count];
    }

    internal void Reset()
    {
        Array.Clear(held);
        Array.Clear(counts);
    }

    internal bool Handle(InputEvent e, int rawMask, out int lane, out bool down, out bool edge, out bool pulse)
    {
        lane = -1;
        edge = down = pulse = false;
        int code;
        if (e is InputEventKey key)
        {
            if (key.Echo) return false;
            code = (int)(key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode);
            down = key.Pressed;
        }
        else if (e is InputEventMouseButton mouse)
        {
            code = PointerKeys.Code(mouse.ButtonIndex);
            down = mouse.Pressed && !mouse.Canceled;
            pulse = mouse.ButtonIndex is >= MouseButton.WheelUp and <= MouseButton.WheelRight;
        }
        else return false;
        if (!map.TryGetValue(code, out var binding)) return false;
        lane = binding.Lane;
        if (binding.RawCandidate && (rawMask & (1 << lane)) != 0) return true;
        if (pulse) edge = down && counts[lane] == 0;
        else if (held[binding.Slot] != down)
        {
            held[binding.Slot] = down;
            edge = down ? ++counts[lane] == 1 : --counts[lane] == 0;
        }
        return true;
    }
}
