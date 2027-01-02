using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// The scene stays modal until the interrupted menu/preview has its output back.
public abstract partial class CalibrationBridge : Node
{
    [Signal] public delegate void PulseEventHandler(int beat);
    [Signal] public delegate void TappedEventHandler(int index, int errorMs);
    [Signal] public delegate void CompletedEventHandler(Godot.Collections.Dictionary result, string error);
    protected abstract IAudioEngine CreateOutput();
    protected IRoundKeyboard? Keyboard { get; set; }
    private enum Phase { Idle, Waiting, Opening, Listening, Returning }
    private Phase phase;
    private AudioBridge? owner;
    private SongPreview? preview;
    private AudioEngineStartRequest? output;
    private CalibrationSession? session;
    private CancellationTokenSource? opening, restore;
    private Task? operation;
    private int[] keys = [];
    private bool raw, cancelled;
    private int beat, sent;
    private string error = "";
    private long since;

    public int CountIn => OffsetMeasurement.CountIn;
    public int Beats => OffsetMeasurement.Beats;
    public int MinimumHits => OffsetMeasurement.MinimumHits;
    public int Bpm => 60000 / OffsetMeasurement.IntervalMs;

    public override void _Ready() => SetProcess(false);

    public void Bind(AudioBridge audio, SongPreview? picker, int mode, string device, int hz, int frames, bool exclusive)
    {
        owner = audio;
        preview = picker;
        output = new("", (AudioBackendKind)mode, device, hz, frames) { PreferExclusive = exclusive };
    }

    public void Begin(int[] bindings, bool rawInput)
    {
        if (phase != Phase.Idle) return;
        keys = bindings;
        raw = rawInput;
        cancelled = false;
        error = "";
        since = Stopwatch.GetTimestamp();
        phase = Phase.Waiting;
        SetProcess(true);
    }

    public void KeyPress(int code)
    {
        if (phase != Phase.Listening) return;
        long at = Stopwatch.GetTimestamp();
        int key = Array.IndexOf(keys, code);
        if (key >= 0) session!.Tap(at, Stopwatch.Frequency, key);
    }

    public void Tap()
    {
        if (phase == Phase.Listening) session!.Tap(Stopwatch.GetTimestamp(), Stopwatch.Frequency);
    }

    public void Cancel(bool lostFocus)
    {
        if (phase == Phase.Idle) return;
        cancelled = true;
        if (lostFocus)
        {
            error = "offset.interrupted";
            restore?.Cancel();
        }
        opening?.Cancel();
        if (phase == Phase.Listening) ReturnOutput();
    }

    public override void _Process(double delta)
    {
        long now = Stopwatch.GetTimestamp();
        switch (phase)
        {
            case Phase.Waiting:
                if (cancelled) { Complete(error); return; }
                if (owner == null || output == null) { Complete("offset.preview"); return; }
                if (owner.Busy() || owner.Measuring || preview?.Busy() == true)
                {
                    if (Stopwatch.GetElapsedTime(since, now).TotalSeconds > 4) Complete("offset.busy");
                    return;
                }
                if (owner.Gain <= 0) { Complete("offset.muted"); return; }
                double gain = owner.Gain;
                try { session = new(CreateOutput(), owner.Session); }
                catch (Exception ex)
                {
                    IssueLog.Warn(ex);
                    Complete(AudioOutputMessage.Error(ex));
                    return;
                }
                owner.BeginCalibration();
                opening = new();
                restore = new();
                operation = Task.Run(() => session.StartAsync(output, gain, opening.Token));
                phase = Phase.Opening;
                break;
            case Phase.Opening:
                if (!operation!.IsCompleted) return;
                if (OutputFailed(operation) || cancelled)
                {
                    ReturnOutput();
                    return;
                }
                session!.Capture(raw ? Keyboard : null, keys);
                sent = 0;
                beat = -1;
                since = now;
                phase = Phase.Listening;
                break;
            case Phase.Listening:
                // Wall time is only a watchdog for a device whose clock stopped.
                if (!session!.Update(now, Stopwatch.Frequency) ||
                    Stopwatch.GetElapsedTime(since, now).TotalMilliseconds > OffsetMeasurement.EndMs + 2500)
                {
                    error = "offset.interrupted";
                    ReturnOutput();
                    return;
                }
                int index = (int)Math.Floor((session.PositionMs - OffsetMeasurement.FirstClickMs) /
                    OffsetMeasurement.IntervalMs);
                if (index > beat && index < CountIn + Beats)
                {
                    beat = index;
                    EmitSignal(SignalName.Pulse, index);
                }
                var taps = session.Measurement;
                int changed = taps.Mask & ~sent;
                if (changed != 0)
                {
                    for (int i = 0; i < Beats; i++)
                        if ((changed & (1 << i)) != 0)
                            EmitSignal(SignalName.Tapped, i, (int)Math.Round(taps.ErrorAt(i), MidpointRounding.AwayFromZero));
                    sent = taps.Mask;
                }
                if (session.Finished) ReturnOutput();
                break;
            case Phase.Returning:
                if (!operation!.IsCompleted) return;
                OutputFailed(operation);
                Complete(error);
                break;
        }
    }

    private bool OutputFailed(Task task)
    {
        if (task.IsCompletedSuccessfully) return false;
        if (task.Exception is { } fault) IssueLog.Warn(fault);
        if (!cancelled && error.Length == 0)
            error = task.Exception != null ? AudioOutputMessage.Error(task.Exception) : "offset.unavailable";
        return true;
    }

    private void ReturnOutput()
    {
        session!.Release();
        phase = Phase.Returning;
        operation = Task.Run(() => session.FinishAsync(restore!.Token));
    }

    private void Complete(string message)
    {
        SetProcess(false);
        phase = Phase.Idle;
        var data = new Godot.Collections.Dictionary();
        if (session != null)
        {
            if (!cancelled && message.Length == 0)
            {
                var taps = session.Measurement;
                var result = taps.Estimate();
                data["offset"] = result.OffsetMs;
                data["deviation"] = result.DeviationMs;
                data["kept"] = result.Kept;
                data["accepted"] = result.Mask;
                data["hits"] = taps.Hits;
                data["stable"] = result.Stable;
                data["issue"] = result.Issue switch
                {
                    TapIssue.TooFew => "offset.too_few",
                    TapIssue.Repeated => "offset.repeated",
                    TapIssue.Drift => "offset.drift",
                    TapIssue.Scattered => "offset.unsteady",
                    _ => ""
                };
            }
            session = null;
            opening!.Dispose();
            restore!.Dispose();
            operation = null;
            opening = restore = null;
            owner!.EndCalibration();
        }
        EmitSignal(SignalName.Completed, data, message);
    }

    public override void _ExitTree()
    {
        Cancel(true);
        if (session != null)
        {
            try { operation!.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { IssueLog.Warn(ex); }
            if (phase == Phase.Opening)
            {
                try { session.FinishAsync(restore!.Token).GetAwaiter().GetResult(); }
                catch (Exception ex) { IssueLog.Warn(ex); }
            }
            if (IsInstanceValid(owner) && owner!.IsInsideTree()) owner.EndCalibration();
            opening!.Dispose();
            restore!.Dispose();
        }
        Keyboard?.Dispose();
    }
}
