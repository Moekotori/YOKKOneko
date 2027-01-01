using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// One gameplay writer per running transport. Raw capture only publishes edges and
// wakes this writer. The renderer requests a stable view, never a second judgement.
// Without a separate input source (touch, replay, autoplay) run inline.
public sealed class RoundDriver : IDisposable
{
    private readonly PlaySession play;
    private readonly IRoundKeyboard? keyboard;
    private readonly int[] bindings;
    private readonly AlternateKey alternate;
    private readonly LaneInputQueue? raw;
    private readonly AutoResetEvent? wake, completed;
    private readonly Thread? writer;
    private readonly PlayTiming? timing;
    private readonly ReceptorLights lights = new();
    private int rawDown, engineDown;
    private enum Work { Raw, Frame, Key, Release, Pause, FocusLost, Offset }
    private readonly record struct Request(Work Kind, LaneInput Input, int Delta = 0)
    {
        public Request(Work kind, long timestamp) : this(kind, new LaneInput(timestamp, 0, false)) { }
    }
    private Request command;
    private int requested;
    private volatile bool stopping;
    private ExceptionDispatchInfo? fault;
    private bool paused;
    private bool inputActive = true;
    public PlayFrame Frame { get; }
    public int RawMask { get; private set; }
    private volatile bool outputInterrupted;
    public bool OutputInterrupted => outputInterrupted;
    public bool Interrupted => outputInterrupted || raw?.Overflowed == true;

    public RoundDriver(PlaySession play, IRoundKeyboard? keyboard, int[] bindings, bool measure = false,
        AlternateKey alternate = default)
    {
        this.play = play;
        this.bindings = bindings;
        this.alternate = alternate;
        Frame = new(play);
        // Seeking and resuming rebuild history, not fresh taps.
        play.Feedback.TakePresses();
        Frame.Publish(play);
        if (measure) timing = new(Stopwatch.Frequency, play.HasRecordedInput ? null : play.SampleTelemetry);
        if (keyboard == null || play.HasRecordedInput) return;
        wake = new(false);
        try
        {
            var destination = new LaneInputQueue(Notify);
            if (InputWarmup.First<RoundDriver>()) InputWarmup.Compile(Apply, Notify, destination.Capture, lights.Change);
            if (timing != null && InputWarmup.First<PlayTiming>()) InputWarmup.Compile(timing.Raw);
            RawMask = keyboard.Begin(bindings, destination, alternate);
            if (RawMask == 0) return;
            raw = destination;
            this.keyboard = keyboard;
            completed = new(false);
            var thread = new Thread(Run)
            {
                IsBackground = true, Name = "YOKKO judgement", Priority = ThreadPriority.AboveNormal
            };
            thread.Start();
            writer = thread;
        }
        catch
        {
            stopping = true;
            keyboard.End();
            completed?.Dispose();
            wake.Dispose();
            throw;
        }
    }

    public void Update(long timestamp) => Submit(new(Work.Frame, timestamp));

    // The view can pick up edges processed since Update without a second
    // request, clock read, or mutation of the published gameplay state.
    public void LatchReceptors()
    {
        if (raw == null || stopping || Interrupted) return;
        var sample = lights.Read(consume: true);
        Frame.LatchReceptors(sample.Down, sample.Presses);
    }

    public void Input(LaneInput edge)
    {
        if (inputActive && (uint)edge.Lane < Frame.Chart.Keys && !Frame.HasRecordedInput) Submit(new(Work.Key, edge));
    }

    public void SetInputActive(bool active, long timestamp)
    {
        ObjectDisposedException.ThrowIf(stopping, this);
        if (Frame.HasRecordedInput || inputActive == active) return;
        inputActive = active;
        if (!active)
        {
            keyboard?.End();
            RawMask = 0;
            Submit(new(Work.Release, timestamp));
        }
        else if (keyboard != null)
            RawMask = keyboard.Begin(bindings, raw!, alternate);
    }

    public int AdjustSong(long timestamp, int delta)
    {
        Submit(new(Work.Offset, new LaneInput(timestamp, 0, false), Math.Clamp(delta, -5, 5)));
        return play.Plan.SongMs;
    }

    public bool TryPause(long timestamp, bool lostFocus)
    {
        Submit(new(lostFocus ? Work.FocusLost : Work.Pause, timestamp));
        return paused;
    }

    private void Notify()
    {
        if (!stopping) wake!.Set();
    }

    // Only the view thread issues requests, with at most one outstanding.
    private void Submit(Request step)
    {
        ObjectDisposedException.ThrowIf(stopping, this);
        if (RawMask != 0 && !keyboard!.Connected) raw!.Invalidate();
        if (writer == null)
        {
            Process(step);
            return;
        }
        command = step;
        Volatile.Write(ref requested, 1);
        wake!.Set();
        completed!.WaitOne();
        fault?.Throw();
    }

    private void Run()
    {
        bool followUp = false;
        while (true)
        {
            if (!followUp) wake!.WaitOne();
            followUp = false;
            if (stopping) return;
            bool publish = Interlocked.Exchange(ref requested, 0) != 0;
            // A frame request can already have drained a coalesced key wakeup.
            if (!publish && !raw!.Pending) continue;
            try
            {
                if (fault == null)
                    Process(publish ? command : new(Work.Raw, Stopwatch.GetTimestamp()));
            }
            catch (Exception ex) { fault = ExceptionDispatchInfo.Capture(ex); }
            finally
            {
                if (publish) completed!.Set();
            }
            // A key newer than the frame cutoff may share its wakeup. Recheck
            // immediately instead of signalling and waiting on our own event.
            // Only a view request grants a follow-up, so a future edge can't spin.
            followUp = publish && raw!.Pending && !Interrupted && !paused && !play.Finished && fault == null;
        }
    }

    private void Process(Request step)
    {
        if (paused || Interrupted) return;
        bool publish = step.Kind != Work.Raw;
        long timestamp = step.Input.Timestamp;
        AudioEngineSnapshot clock = default;
        if (!play.Finished)
        {
            if (!play.TryReadClock(out clock))
            {
                outputInterrupted = true;
                return;
            }
            if (raw != null)
                while (raw.TryRead(timestamp, out var edge))
                {
                    long dispatch = timing == null ? 0 : Stopwatch.GetTimestamp();
                    Apply(clock, edge, ref rawDown);
                    timing?.Raw(edge.Timestamp, dispatch, Stopwatch.GetTimestamp());
                    if (play.Finished || Interrupted) break;
                }
            if (publish && !play.Finished && !Interrupted)
            {
                if (step.Kind == Work.Key)
                {
                    timing?.Engine();
                    Apply(clock, step.Input, ref engineDown);
                }
                else
                {
                    if (step.Kind == Work.Release) ReleaseHeld(clock, timestamp);
                    if (!play.Finished) play.Tick(clock, timestamp, Stopwatch.Frequency);
                    if (step.Kind == Work.Offset && !play.Finished) play.AdjustSong(step.Delta);
                    if (step.Kind is Work.Pause or Work.FocusLost)
                        paused = play.TryPause(step.Kind == Work.FocusLost);
                }
            }
        }
        if (publish)
        {
            bool nextFrame = step.Kind == Work.Frame;
            int presses = Frame.HasRecordedInput ? play.Feedback.TakePresses() : lights.Read(consume: nextFrame).Presses;
            Frame.Publish(play, presses, nextFrame);
            Frame.Motion.Anchor(play, step.Kind is Work.Frame or Work.Key ? clock : default, timestamp);
            if (nextFrame && timing != null && clock.Status.IsRunning)
                Frame.Timing = timing.Frame(timestamp, clock);
        }
    }

    private void ReleaseHeld(in AudioEngineSnapshot clock, long timestamp)
    {
        // Alt-Tab can hide every subsequent up edge. Record one release per
        // held lane, even when several sources were holding it.
        raw?.ResetAfterCapture();
        engineDown |= rawDown;
        rawDown = 0;
        for (int lane = 0; lane < Frame.Chart.Keys && !play.Finished; lane++)
            if ((engineDown & (1 << lane)) != 0)
                Apply(clock, new(timestamp, lane, false), ref engineDown);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Apply(in AudioEngineSnapshot clock, LaneInput edge, ref int source)
    {
        if ((uint)edge.Lane >= Frame.Chart.Keys) return;
        int bit = 1 << edge.Lane;
        int before = rawDown | engineDown;
        source = edge.Down ? source | bit : source & ~bit;
        if (before == (rawDown | engineDown)) return;
        play.Tick(clock, edge.Timestamp, Stopwatch.Frequency, edge.Lane, edge.Down, timing?.Capture(edge.Timestamp) ?? default);
        lights.Change(bit, edge.Down);
    }

    public void Dispose()
    {
        if (stopping) return;
        stopping = true;
        keyboard?.End();
        wake?.Set();
        writer?.Join();
        completed?.Dispose();
        wake?.Dispose();
    }
}
