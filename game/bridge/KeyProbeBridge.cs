using System;
using System.Diagnostics;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class KeyProbeBridge : Node
{
    [Signal] public delegate void LaneChangedEventHandler(int index, bool down, int count,
        double holdMs, double gapMs, double shortestMs);
    [Signal] public delegate void TrialChangedEventHandler(int index, int chain, int best, bool rapidComplete,
        bool expired, double longestMs, int earlyUps, bool holdComplete);
    [Signal] public delegate void SummaryEventHandler(int held, int peak, int presses);
    [Signal] public delegate void ResultsEventHandler(int rapidDone, int holdDone, int repeats,
        double chordMs, int interruptedLane, bool chordComplete);
    [Signal] public delegate void InterruptedEventHandler();
    internal IRoundKeyboard? Keyboard { get; set; }
    internal KeyProbe? Session { get; private set; }
    internal long TraceEnd { get; private set; }
    public int RepeatGoal => KeyExercises.RepeatGoal;
    public int HoldSeconds => KeyExercises.HoldSeconds;
    public int GapLimitMs { get; set; } = 100;
    private int[] bindings = [];
    private LaneBindings inputs = null!;
    private long nextReport;
    private int live;

    public override void _Ready() => Stop();

    public int Begin(int[] keys, bool raw, int centerAlternate) => BeginLayout(keys, raw, centerAlternate, []);

    public int BeginLayout(int[] keys, bool raw, int centerAlternate, int[] additional)
    {
        Stop();
        bindings = keys;
        var alternate = new AlternateKey(keys.Length / 2, centerAlternate);
        inputs = new(keys, alternate, additional);
        Session = new(raw ? Keyboard : null, inputs.ProbeKeys, GapLimitMs, alternate);
        live = 0;
        nextReport = 0;
        SetProcessInput(true);
        SetProcess(true);
        return Session.RawMask;
    }

    public void Stop()
    {
        SetProcessInput(false);
        SetProcess(false);
        Session?.Dispose();
        Session = null;
        TraceEnd = 0;
    }

    public override void _Input(InputEvent input)
    {
        if (Session == null || input is not (InputEventKey or InputEventMouseButton)) return;
        long at = Stopwatch.GetTimestamp();
        if (!inputs.Handle(input, Session.RawMask, out int lane, out bool down, out bool edge, out bool pulse)) return;
        if (input is InputEventKey) GetViewport().SetInputAsHandled();
        if (!edge) return;
        Session.Engine(new(at, lane, down));
        if (pulse) Session.Engine(new(at, lane, false));
    }

    private static double Milliseconds(long ticks) => ticks < 0 ? -1 : ticks * 1000d / Stopwatch.Frequency;

    public override void _Process(double delta)
    {
        if (Session is not { } probe) return;
        long now = Stopwatch.GetTimestamp();
        if (!probe.TryUpdate(now, out int changed))
        {
            Stop();
            EmitSignal(SignalName.Interrupted);
            return;
        }
        TraceEnd = probe.Held == 0 ? probe.LastEdge : now;
        // Update durations and expiry at 20 Hz. Only actual input can add a
        // repeat or break a hold, regardless of UI frame cadence.
        if (changed == 0 && (live == 0 || now < nextReport)) return;
        changed |= live;
        live = 0;
        nextReport = now + Stopwatch.Frequency / 20;
        int rapidDone = 0, holdDone = 0;
        for (int i = 0; i < bindings.Length; i++)
        {
            var lane = probe.Lane(i);
            if (lane.Count == 0) continue;
            var result = probe.Progress(i, now);
            if (result.RapidComplete) rapidDone++;
            if (result.HoldComplete) holdDone++;
            if (lane.Down || !result.GapExpired) live |= 1 << i;
            if ((changed & (1 << i)) == 0) continue;
            EmitSignal(SignalName.LaneChanged, i, lane.Down, lane.Count, Milliseconds(result.Hold),
                Milliseconds(lane.Gap), Milliseconds(lane.ShortestGap));
            EmitSignal(SignalName.TrialChanged, i, result.Chain, result.BestChain, result.RapidComplete,
                result.GapExpired, Milliseconds(result.Longest), result.EarlyUps, result.HoldComplete);
        }
        EmitSignal(SignalName.Summary, probe.Held, probe.Peak, probe.Presses);
        var trials = probe.Exercises;
        EmitSignal(SignalName.Results, rapidDone, holdDone, trials.Repeats, Milliseconds(trials.BestChord(now)),
            trials.InterruptedLane, trials.ChordComplete(now));
    }

    public override void _ExitTree()
    {
        Stop();
        Keyboard?.Dispose();
    }
}
