using System;
using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

// Godot delivers an up/cancel at the final pointer position. Release the original
// lane, and only after its last touch or fallback physical key has lifted.
internal sealed class LaneContacts
{
    private readonly int[] fingers = new int[32], held = new int[PlayChart.MaxLanes];
    private readonly bool[] keyboard = new bool[PlayChart.MaxLanes];

    public void Reset()
    {
        Array.Fill(fingers, -1);
        Array.Clear(held);
        Array.Clear(keyboard);
    }

    public bool KeyChanged(int lane, bool down)
    {
        if (keyboard[lane] == down) return false;
        keyboard[lane] = down;
        return Changed(lane, down);
    }

    public bool Touch(InputEventScreenTouch touch, int target, out int lane, out bool down)
    {
        lane = -1;
        down = touch.Pressed && !touch.Canceled;
        if ((uint)touch.Index >= fingers.Length) return false;
        ref int previous = ref fingers[touch.Index];
        if (down)
        {
            if (previous >= 0 || target < 0) return false;
            lane = previous = target;
        }
        else
        {
            if (previous < 0) return false;
            lane = previous;
            previous = -1;
        }
        return Changed(lane, down);
    }

    public bool Changed(int lane, bool down) => down ? ++held[lane] == 1 : --held[lane] == 0;
}
