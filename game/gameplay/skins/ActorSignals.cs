using System;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Gameplay;

// Keep presentation events independent of draw count. Even two hits of the
// same grade on one key carry different sequence numbers.
internal sealed class ActorSignals(ActorPlayback playback)
{
    private readonly double[] last = new double[7];
    private ulong hits;
    private int down, holds;

    private void Lane(int lane, bool pressed, bool holding, double stamp, int grade)
    {
        if (pressed) down |= 1 << lane;
        if (holding) holds |= 1 << lane;
        int shift = lane * 8;
        if (!double.IsFinite(stamp)) hits &= ~(255UL << shift);
        else if (stamp != last[lane] || (byte)(hits >> shift) == 0)
        {
            int serial = ((byte)(hits >> shift) + 8) & 248;
            hits = (hits & ~(255UL << shift)) | (ulong)(serial | grade + 1) << shift;
        }
        last[lane] = stamp;
    }

    public void Round(PlayFrame play, double now, double beats)
    {
        down = holds = 0;
        for (int i = 0; i < play.Chart.Keys; i++)
        {
            ref readonly var state = ref play.Lane(i);
            Lane(i, play.ReceptorLit(i), state.Sustaining, state.HitMs, (int)state.HitGrade);
        }
        playback.Submit(new(Math.Max(0, now) / 1000, beats, 60000 / play.Chart.Timing.PeriodAt(now),
            down, holds, hits, play.Result.Combo));
    }

    public void DemoLane(int lane, bool pressed, bool holding)
    {
        int previous = down;
        down &= ~(1 << lane);
        holds &= ~(1 << lane);
        bool rising = pressed && (previous & (1 << lane)) == 0;
        if (rising) Lane(lane, pressed, holding, last[lane] + 1, 0);
        else
        {
            if (pressed) down |= 1 << lane;
            if (holding) holds |= 1 << lane;
        }
    }

    public void Demo(double seconds) => playback.Submit(new(seconds, seconds * 2, 120, down, holds, hits, (int)(seconds * 2)));
}
