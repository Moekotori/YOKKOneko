using System;
using System.Diagnostics;
using Godot;
using YokkoNeko.Bridge;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Gameplay;

// Convert rotation into the same edges as a key or touch. Only this adapter
// knows about joystick axes, wheel steps and the idle timeout.
internal sealed class ScratchControls
{
    private struct Deck
    {
        public float? Last;
        public int Direction;
        public long Release;
        public long Tail;
    }

    private readonly Deck[] decks = new Deck[2];
    private BmsLayout layout;
    private int axis;
    private int firstDevice, secondDevice;
    private PlayBridge bridge = null!;
    private LaneContacts contacts = null!;

    public void Reset(BmsLayout mode, int selectedAxis, PlayBridge source, LaneContacts keys)
    {
        layout = mode;
        axis = selectedAxis;
        bridge = source;
        contacts = keys;
        Array.Clear(decks);
        if (!layout.Manual || axis < 0) return;
        var devices = Godot.Input.GetConnectedJoypads();
        firstDevice = devices.Count > 0 ? devices[0] : 0;
        secondDevice = devices.Count > 1 ? devices[1] : -1;
        if (devices.Count > 0)
        {
            decks[0].Last = Godot.Input.GetJoyAxis(firstDevice, (JoyAxis)axis);
            if (layout.Double)
                decks[1].Last = secondDevice >= 0 ? Godot.Input.GetJoyAxis(secondDevice, (JoyAxis)axis)
                    : Godot.Input.GetJoyAxis(firstDevice, (JoyAxis)(axis ^ 1));
        }
    }

    public bool Input(InputEvent input, long at)
    {
        if (!layout.Manual) return false;
        if (input is InputEventMouseButton { Pressed: true } wheel &&
            wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            int side = layout.Double && wheel.Position.X >= bridge.GetViewport().GetVisibleRect().GetCenter().X ? 1 : 0;
            Spin(side, 0, at);
            return true;
        }
        if (axis < 0 || input is not InputEventJoypadMotion motion) return false;
        int deck;
        if (motion.Device == firstDevice && (int)motion.Axis == axis) deck = 0;
        else if (layout.Double && (secondDevice >= 0
            ? motion.Device == secondDevice && (int)motion.Axis == axis
            : motion.Device == firstDevice && (int)motion.Axis == (axis ^ 1))) deck = 1;
        else return false;
        ref var state = ref decks[deck];
        float value = motion.AxisValue;
        if (state.Last is not float previous)
        {
            state.Last = value;
            return true;
        }
        float travel = value - previous;
        // Continuous encoders wrap at the ends of the normalised axis range.
        if (travel > 1) travel -= 2;
        if (travel < -1) travel += 2;
        if (Math.Abs(travel) < .012f) return true;
        state.Last = value;
        Spin(deck, Math.Sign(travel), at);
        return true;
    }

    private void Spin(int side, int direction, long at)
    {
        int lane = side == 0 ? 0 : layout.Lanes - 1;
        ref var deck = ref decks[side];
        // Backspin ends a charge. Continuing in that direction must not hit
        // another head until the player stops or reverses again.
        if (at < deck.Tail && direction != 0 && direction == deck.Direction)
        {
            deck.Tail = at + Stopwatch.Frequency / 10;
            return;
        }
        deck.Tail = 0;
        if (deck.Release > at && direction != 0 && deck.Direction == -direction &&
            bridge.Live is { Rules: { ChargeNotes: true, TimedRelease: true } } play && play.Lane(lane).Holding)
        {
            Release(side, at);
            deck.Direction = direction;
            deck.Tail = at + Stopwatch.Frequency / 10;
            return;
        }
        if (deck.Release != 0 && (direction == 0 || direction != deck.Direction) &&
            bridge.Live?.Lane(lane).Holding != true)
            Release(side, at);
        if (deck.Release == 0 && contacts.Changed(lane, true)) bridge.InputAt(at, lane, true);
        deck.Direction = direction;
        deck.Release = at + Stopwatch.Frequency / 10;
    }

    public void Update(long now)
    {
        if (layout.Double && decks[1].Release != 0 && decks[1].Release < decks[0].Release && now >= decks[1].Release)
            Release(1, decks[1].Release);
        for (int i = 0; i < layout.Sides; i++)
            if (decks[i].Release != 0 && now >= decks[i].Release) Release(i, decks[i].Release);
    }

    private void Release(int side, long at)
    {
        int lane = side == 0 ? 0 : layout.Lanes - 1;
        decks[side].Release = 0;
        if (contacts.Changed(lane, false)) bridge.InputAt(at, lane, false);
    }
}
