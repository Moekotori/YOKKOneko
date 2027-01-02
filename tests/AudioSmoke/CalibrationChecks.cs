using System.Diagnostics;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Audio;
using YokkoNeko.Windows.Audio.Decoding;

internal static class CalibrationChecks
{
    public static async Task Run()
    {
        // Render the entire dry signal without playing it. Deliberately split a
        // click across irregular block boundaries at each supported mix rate.
        foreach (int rate in new[] { 44100, 48000, 96000 })
        {
            using var samples = DecodedAudioSource.Calibration(rate, [1, 1, .25f, .25f]);
            var first = new float[(rate / 2 + 1) * 2];
            if (samples.Read(first) != first.Length || first[^2] != 1 || first[^1] != 1 ||
                first.AsSpan(0, first.Length - 2).ContainsAnyExcept(0f))
                throw new Exception("Unexpected first pulse or non-silent lead-in");
            var block = new float[734];
            int count = 1, frames = first.Length / 2, read;
            bool tail = true;
            while ((read = samples.Read(block)) > 0)
            {
                for (int i = 0; i < read; i += 2, frames++)
                {
                    if (block[i] != block[i + 1]) throw new Exception("Mismatched channels");
                    if (tail)
                    {
                        if (block[i] != .25f) throw new Exception("Missing click tail");
                        tail = false;
                        continue;
                    }
                    if (block[i] == 0) continue;
                    if (block[i] != 1) throw new Exception("Unexpected signal between pulses");
                    int ms = OffsetMeasurement.FirstClickMs + count++ * OffsetMeasurement.IntervalMs;
                    if (frames != rate * ms / 1000) throw new Exception("Click onset drift");
                    tail = true;
                }
            }
            if (tail || count != OffsetMeasurement.CountIn + OffsetMeasurement.Beats) throw new Exception("Missing pulse");
        }
        var previous = new NativeAudioEngine();
        previous.SetMixVolumes(0, 0, 0);
        await using var playback = new AudioSession(previous);
        var output = new AudioEngineStartRequest("", AudioBackendKind.SharedWasapi, "", 0, 0);
        await playback.PlayAsync(output with { CalibrationClicks = true });
        var clicks = new NativeAudioEngine();
        var run = new CalibrationSession(clicks, playback);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            await run.StartAsync(output, 0, deadline.Token);
            await Task.Delay(145, deadline.Token);
            if (!run.Update(Stopwatch.GetTimestamp(), Stopwatch.Frequency) || run.PositionMs <= 0 ||
                !playback.IsPaused || clicks.MusicVolume != 0) throw new Exception("Calibration clock did not advance");
            // A queued key must map to its capture time, even if two events
            // share a single output snapshot on a later frame.
            var snapshot = clicks.Snapshot;
            long now = Stopwatch.GetTimestamp(), hz = Stopwatch.Frequency;
            if (!clicks.TryGetPlaybackTimeAtTimestamp(snapshot, now - hz / 20, hz, out double firstTap) ||
                !clicks.TryGetPlaybackTimeAtTimestamp(snapshot, now - hz / 40, hz, out double secondTap) ||
                Math.Abs(secondTap - firstTap - 25) > 0.1)
                throw new Exception("Calibration output lost timestamp correlation");
        }
        finally { await run.FinishAsync(default); }
        if (playback.IsPaused || !playback.Snapshot.Status.IsRunning) throw new Exception("Preview did not resume");
        Console.WriteLine("Calibration PCM timing at 44.1/48/96 kHz and muted Windows transport passed.");
    }
}
