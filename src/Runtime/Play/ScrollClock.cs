using System.Diagnostics;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// The writer publishes an existing endpoint observation, never another device read.
// The renderer can align the field with the draw without advancing any game state.
internal sealed class ScrollClock
{
    private static readonly long Limit = Stopwatch.Frequency * 8 / 1000;
    private const double HalfLifeMs = 20, JitterLimitMs = 1.5;
    private ITimestampedAudioClock? timeline;
    private AudioEngineSnapshot sample;
    private long update;
    private int offset;
    private double previous = double.NegativeInfinity;
    private double correctionMs;
    private long correctionTicks;

    internal void Anchor(PlaySession play, in AudioEngineSnapshot clock, long timestamp)
    {
        var next = clock.ClockCorrelation.IsValid ? play.ScrollTimeline : null;
        if (next == null || timeline != next || sample.StreamId != clock.StreamId)
        {
            previous = double.NegativeInfinity;
            correctionMs = correctionTicks = 0;
        }
        else if (sample.ClockCorrelation.ObservationTimestamp != clock.ClockCorrelation.ObservationTimestamp)
        {
            correctionMs = Correction(sample.ClockCorrelation, clock.ClockCorrelation);
            correctionTicks = (long)Math.Round(correctionMs * Stopwatch.Frequency / 1000);
        }
        timeline = next;
        sample = clock;
        update = timestamp;
        offset = play.Plan.OffsetMs + play.Plan.DisplayDelayMs;
    }

    // Compare the two endpoint observations at the same instant, before
    // applying the rate timeline. Decay small changes once per device update,
    // independently of draw frequency. Never smooth a stop or a discontinuity.
    private double Correction(in AudioClockCorrelation last, in AudioClockCorrelation current)
    {
        if (last.SampleRate != current.SampleRate || last.PresentedFramePosition == 0 ||
            current.PresentedFramePosition <= last.PresentedFramePosition ||
            !current.TryGetOutputTimeAtTimestamp(last.ObservationTimestamp, last.TimestampFrequency, out double atLast))
            return 0;
        double elapsed = current.PresentedTimeMilliseconds - atLast;
        double error = last.PresentedTimeMilliseconds + correctionMs - atLast;
        if (elapsed is <= 0 or > 50 || Math.Abs(error) > JitterLimitMs) return 0;
        return error * Math.Pow(.5, elapsed / HalfLifeMs);
    }

    internal double At(long timestamp, double displayMs)
    {
        if (timeline == null) return displayMs;
        // A stalled draw must not run far ahead of the last published notes.
        long draw = Math.Min(timestamp + correctionTicks, update + Limit);
        if (timestamp > update && draw > update && timeline.TryGetPlaybackTimeAtTimestamp(sample, draw, Stopwatch.Frequency,
                out double position) && double.IsFinite(position))
            displayMs = Math.Max(displayMs, position - offset);
        return previous = Math.Max(previous, displayMs);
    }
}
