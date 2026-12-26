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
    private readonly LaneInputQueue? raw;
    private readonly AutoResetEvent? wake, completed;
    private readonly Thread? writer;
    private readonly PlayTiming? timing;
    private readonly double[] presses = new double[Core.Play.PlayChart.MaxLanes];
    private readonly ReceptorLights lights = new();
    private int rawDown, engineDown;
    private enum Work { Raw, Frame, Key, Pause, FocusLost }
    private readonly record struct Request(Work Kind, LaneInput Input)
    {
        public Request(Work kind, long timestamp) : this(kind, new LaneInput(timestamp, 0, false)) { }
    }
    private Request command;
    private int requested;
    private volatile bool stopping;
    private ExceptionDispatchInfo? fault;
    private bool paused;
    public PlayFrame Frame { get; }
    public int RawMask { get; }
    private volatile bool outputInterrupted;
    public bool OutputInterrupted => outputInterrupted;
    public bool Interrupted => outputInterrupted || raw?.Overflowed == true;

    public RoundDriver(PlaySession play, IRoundKeyboard? keyboard, int[] bindings, bool measure = false)
    {
        this.play = play;
        Array.Fill(presses, double.NegativeInfinity);
        Frame = new(play);
        Frame.Publish(play, presses);
        if (measure) timing = new(Stopwatch.Frequency, play.HasRecordedInput ? null : play.SampleTelemetry);
        if (keyboard == null || play.HasRecordedInput) return;
        wake = new(false);
        try
        {
            var destination = new LaneInputQueue(Notify);
            if (InputWarmup.First<RoundDriver>()) InputWarmup.Compile(Apply, Notify, destination.Capture, lights.Change);
            if (timing != null && InputWarmup.First<PlayTiming>()) InputWarmup.Compile(timing.Raw);
            RawMask = keyboard.Begin(bindings, destination);
            if (RawMask == 0) return;
            raw = destination;
            this.keyboard = keyboard;
            completed = new(false);
            var thread = new Thread(Run)
            {
                IsBackground = true, Name = "Neko judgement", Priority = ThreadPriority.AboveNormal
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
        if ((uint)edge.Lane < Frame.Chart.Keys && !Frame.HasRecordedInput) Submit(new(Work.Key, edge));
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
        if (keyboard != null && !keyboard.Connected) raw!.Invalidate();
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
                    play.Tick(clock, timestamp, Stopwatch.Frequency);
                    if (step.Kind is Work.Pause or Work.FocusLost)
                        paused = play.TryPause(step.Kind == Work.FocusLost);
                }
            }
        }
        if (publish)
        {
            bool nextFrame = step.Kind == Work.Frame;
            Frame.Publish(play, presses, lights.Read(consume: nextFrame).Presses, nextFrame);
            if (nextFrame && timing != null && clock.Status.IsRunning)
                Frame.Timing = timing.Frame(timestamp, clock);
        }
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
        if (edge.Down) presses[edge.Lane] = play.Judge.TimeMs;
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
