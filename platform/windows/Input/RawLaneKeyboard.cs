using System;
using System.Diagnostics;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Input;

// The receiver has its own message queue. Never reuse its bindings or queued edges across starts.
public sealed class RawLaneKeyboard(nint owner) : IRoundKeyboard
{
    private RawKeyboardWindow? receiver;
    private long nextCheck;
    public string Status { get; private set; } = "idle";

    internal static int Map(int[] physicalKeys, int[] lanes, AlternateKey alternate)
    {
        Array.Fill(lanes, -1);
        int mask = 0;
        for (int i = 0; i < Math.Min(physicalKeys.Length, Core.Play.PlayChart.MaxLanes); i++)
        {
            int scan = PhysicalScanCodes.Binding(physicalKeys[i]);
            if (scan < 0) continue;
            if (alternate.Code != 0 && i == alternate.Lane)
            {
                // RawMask routes whole lanes. Fall back to Godot for both keys together.
                int other = PhysicalScanCodes.Binding(alternate.Code);
                if (other < 0 || other == scan) continue;
                lanes[other] = alternate.Slot;
            }
            lanes[scan] = i;
            mask |= 1 << i;
        }
        return mask;
    }

    public int Begin(int[] physicalKeys, LaneInputQueue destination, AlternateKey alternate = default)
    {
        End();
        var lanes = new int[PhysicalScanCodes.Count];
        int mask = Map(physicalKeys, lanes, alternate);
        if (mask == 0) { Status = "unsupported-bindings"; return 0; }
        receiver = RawKeyboardWindow.Open(owner, lanes, destination);
        if (receiver == null) { Status = "engine-input"; return 0; }
        nextCheck = 0;
        Status = "ready";
        return mask;
    }

    public void End()
    {
        receiver?.Dispose();
        receiver = null;
        Status = "idle";
    }

    public void Dispose() => End();

    public bool Connected
    {
        get
        {
            if (receiver == null) return false;
            // Another registration (e.g. a change to mouse capture) can displace ours.
            long now = Stopwatch.GetTimestamp();
            if (now >= nextCheck)
            {
                if (!receiver.OwnsKeyboard()) return false;
                nextCheck = now + Stopwatch.Frequency / 4;
            }
            return true;
        }
    }
}
