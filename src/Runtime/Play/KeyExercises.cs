namespace YokkoNeko.Runtime.Play;

// Digital observations only. A fast up/down pair cannot establish how far
// the switch moved or whether a keyboard's firmware has Rapid Trigger enabled.
public sealed class KeyExercises
{
    public const int RepeatGoal = 3;
    public const int HoldSeconds = 2;
    private readonly long gapLimit, holdTarget;
    private readonly Trial[] trials;
    private long chordStart = -1, bestChord;
    private bool lastChordComplete;
    public int Repeats { get; private set; }
    public int InterruptedLane { get; private set; } = -1;
    public bool IsRepeat(long gap) => gap >= 0 && gap <= gapLimit;

    private struct Trial
    {
        public int Chain, BestChain, EarlyUps;
        public long BestHold;
    }

    public KeyExercises(int keys, long frequency, int gapMs)
    {
        if (gapMs <= 0 || frequency <= 0) throw new ArgumentOutOfRangeException(null, "issue.keys.timing");
        gapLimit = frequency * gapMs / 1000;
        holdTarget = frequency * HoldSeconds;
        trials = new Trial[keys];
    }

    // Called for every edge after the history and pressed count have changed,
    // including a release immediately followed by a press in the same frame.
    internal void Observe(LaneInput edge, KeyHistory lane, int held)
    {
        ref var trial = ref trials[edge.Lane];
        if (edge.Down)
        {
            if (IsRepeat(lane.Gap))
            {
                Repeats++;
                trial.BestChain = Math.Max(trial.BestChain, ++trial.Chain);
            }
            else trial.Chain = 0;
            if (held == trials.Length) chordStart = edge.Timestamp;
            return;
        }
        trial.BestHold = Math.Max(trial.BestHold, lane.Hold);
        if (lane.Hold < holdTarget) trial.EarlyUps++;
        if (chordStart < 0) return;
        long duration = edge.Timestamp - chordStart;
        lastChordComplete = duration >= holdTarget;
        InterruptedLane = lastChordComplete ? -1 : edge.Lane;
        bestChord = Math.Max(bestChord, duration);
        chordStart = -1;
    }

    public long BestChord(long now) => chordStart < 0 ? bestChord : Math.Max(bestChord, now - chordStart);
    public bool ChordComplete(long now) => chordStart < 0 ? lastChordComplete : now - chordStart >= holdTarget;

    internal KeyProgress Progress(int index, KeyHistory lane, long now)
    {
        ref var trial = ref trials[index];
        long duration = lane.Down ? Math.Max(0, now - lane.Recent(0).Start) : lane.Hold;
        long longest = Math.Max(duration, trial.BestHold);
        bool expired = !lane.Down && lane.Count != 0 && now - lane.Recent(0).End > gapLimit;
        return new(expired ? 0 : trial.Chain, trial.BestChain, trial.BestChain >= RepeatGoal, expired,
            duration, longest, longest >= holdTarget, trial.EarlyUps);
    }
}

public readonly record struct KeyProgress(int Chain, int BestChain, bool RapidComplete, bool GapExpired,
    long Hold, long Longest, bool HoldComplete, int EarlyUps);
