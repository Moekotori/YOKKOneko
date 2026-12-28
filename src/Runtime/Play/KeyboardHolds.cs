using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

public readonly record struct AlternateKey(int Lane, int Code)
{
    public int Slot => Lane + PlayChart.MaxLanes;
    public int Resolve(int code, int primaryLane) => Code != 0 && Code == code ? Slot : primaryLane;
}

// One bit per physical binding. The upper half holds alternate keys for the same lanes.
public struct KeyboardHolds
{
    private ulong held;
    public readonly bool Empty => held == 0;
    public readonly bool Down(int lane) => ((held | held >> PlayChart.MaxLanes) & (1UL << lane)) != 0;

    public bool Change(int slot, bool down, out int lane)
    {
        lane = slot % PlayChart.MaxLanes;
        ulong bit = 1UL << slot;
        if (((held & bit) != 0) == down) return false;
        bool before = Down(lane);
        held ^= bit;
        return before != Down(lane);
    }
}
