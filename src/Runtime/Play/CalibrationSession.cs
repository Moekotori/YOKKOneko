using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// The short calibration stream owns its capture and clock. Park the menu or
// preview transport while retaining its lease, playback rate and paused state.
public sealed class CalibrationSession(IAudioEngine clicks, AudioSession? previous)
{
    private readonly AudioSession track = new(clicks);
    private readonly LaneInputQueue edges = new();
    private IRoundKeyboard? keyboard;
    private bool resume;
    private bool clockLost;
    public OffsetMeasurement Measurement { get; } = new();
    public int RawMask { get; private set; }
    public double PositionMs { get; private set; }
    public bool Finished => PositionMs >= OffsetMeasurement.EndMs;

    public async Task StartAsync(AudioEngineStartRequest output, double gain, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (previous is { HasTrack: true, IsPaused: false })
        {
            await previous.PauseAsync().ConfigureAwait(false);
            resume = true;
        }
        track.Mix?.SetMixVolumes(gain, 0, 0);
        await track.PlayAsync(output with { CalibrationClicks = true }, token).ConfigureAwait(false);
    }

    public void Capture(IRoundKeyboard? source, int[] bindings)
    {
        keyboard = source;
        RawMask = keyboard?.Begin(bindings, edges) ?? 0;
    }

    public void Release()
    {
        keyboard?.End();
        keyboard = null;
        RawMask = 0;
    }

    public void Tap(long timestamp, long frequency, int key = -1)
    {
        if (key >= 0 && (RawMask & (1 << key)) != 0) return;
        var snapshot = track.Snapshot;
        Drain(snapshot, timestamp, frequency);
        Record(snapshot, timestamp, frequency);
    }

    // One snapshot projects all pending edges onto the output timeline.
    public bool Update(long timestamp, long frequency)
    {
        if (RawMask != 0 && (!keyboard!.Connected || edges.Overflowed)) return false;
        var snapshot = track.Snapshot;
        if (!snapshot.Status.IsRunning || snapshot.Status.IsFaulted || snapshot.Status.HasUnderrun) return false;
        Drain(snapshot, timestamp, frequency);
        PositionMs = snapshot.PlaybackTimeMilliseconds;
        return !clockLost;
    }

    private void Drain(AudioEngineSnapshot snapshot, long timestamp, long frequency)
    {
        while (edges.TryRead(timestamp, out var edge))
            if (edge.Down) Record(snapshot, edge.Timestamp, frequency);
    }

    private void Record(AudioEngineSnapshot snapshot, long timestamp, long frequency)
    {
        // A frame-time fallback would turn dispatch delay into a global offset.
        if (track.Timeline is { } clock &&
            clock.TryGetPlaybackTimeAtTimestamp(snapshot, timestamp, frequency, out double ms) &&
            double.IsFinite(ms))
            Measurement.Tap(ms);
        else if (snapshot.PlaybackTimeMilliseconds >= OffsetMeasurement.FirstTapMs - OffsetMeasurement.WindowMs)
            clockLost = true;
    }

    public async Task FinishAsync(CancellationToken restore)
    {
        try { await track.DisposeAsync().ConfigureAwait(false); }
        finally
        {
            if (resume && !restore.IsCancellationRequested && previous!.IsPaused)
                await previous.ResumeAsync(restore).ConfigureAwait(false);
        }
    }
}
