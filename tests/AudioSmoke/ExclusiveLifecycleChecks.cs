using System.Diagnostics;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Windows.Audio;

internal static class ExclusiveLifecycleChecks
{
    // Opt-in only. Use a named, idle secondary device. Program has muted all three buses.
    public static async Task Run(AudioSession session, NativeAudioEngine engine,
        IReadOnlyList<AudioDeviceInfo> devices, string name, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var device = devices.Single(d => d.Backend == AudioBackendKind.SharedWasapi &&
            d.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        if (device.IsDefault || string.IsNullOrWhiteSpace(device.Id))
            throw new ArgumentException("Use a named secondary device.");

        await engine.PrepareSamplesAsync([path]);
        if (!engine.TryGetPreparedSampleHandle(path, out var sample)) throw new Exception("Missing sample");
        var request = new AudioEngineStartRequest(path, AudioBackendKind.SharedWasapi, device.Id, 0, 0,
            StartMilliseconds: 250) { PreferExclusive = true };
        await session.PlayAsync(request);
        var first = await Observe(request.StartMilliseconds);
        await session.PauseAsync();
        var held = session.Snapshot.PlaybackTimeMilliseconds;
        if (!session.IsPaused || engine.Status.IsRunning || held < first.PlaybackTimeMilliseconds || Maps(first))
            throw new Exception("Pause did not release output and invalidate the old clock.");
        await session.ResumeAsync();
        var resumed = await Observe(held);
        if (resumed.StreamId == first.StreamId || Maps(first)) throw new Exception("Retained stale stream.");
        await session.StopAsync();
        if (engine.Status.IsRunning || Maps(resumed)) throw new Exception("Endpoint not released.");
        Console.WriteLine($"Exclusive pause/resume passed at {held:F2} ms. Previous clocks rejected.");

        bool Maps(AudioEngineSnapshot state) => engine.TryGetPlaybackTimeAtTimestamp(state,
            Stopwatch.GetTimestamp(), Stopwatch.Frequency, out _);

        async Task<AudioEngineSnapshot> Observe(double start)
        {
            long returned = Stopwatch.GetTimestamp();
            if (!engine.TriggerPreparedSample(sample, .5)) throw new Exception("Prepared sample did not survive open.");
            await Task.Delay(45);
            var state = session.Snapshot;
            var status = state.Status;
            double elapsed = Stopwatch.GetElapsedTime(returned).TotalMilliseconds;
            var clock = state.ClockCorrelation;
            double played = state.PlaybackTimeMilliseconds - start;
            var period = status.DevicePeriodFrames * 1000.0 / status.SampleRate;
            Console.WriteLine($"{status.ActiveBackend} {status.SampleRate} Hz, period {period:F3} ms, " +
                $"played {played:F2} ms in {elapsed:F2} ms, callbacks {status.CallbackCount}, " +
                $"underruns {status.UnderrunCount}, fallback {status.ExclusiveFallbackReason}");
            if (!status.IsExclusive || !status.IsRunning || status.ActiveBackend != AudioBackendKind.WasapiExclusive ||
                !clock.IsValid || !Maps(state) || status.HasUnderrun || status.CallbackCount == 0 || period is <= 0 or > 5 ||
                played <= 0 || !engine.TryGetPlaybackTimeAtTimestamp(state, clock.ObservationTimestamp,
                    clock.TimestampFrequency, out var at) || Math.Abs(at - start - clock.PresentedTimeMilliseconds) > .2 ||
                Math.Abs(played - elapsed) > 20 || status.CallbackCount * period > elapsed + 20)
                throw new Exception("Check that startup silence did not enter the song, callback counters or clock.");
            return state;
        }
    }
}
