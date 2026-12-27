using System.Diagnostics;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Windows.Audio;
using YokkoNeko.Windows.Audio.Decoding;
using YokkoNeko.Windows.Audio.Native;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

if (args is [] or ["--id3"])
{
    Id3HeaderChecks.Run();
    if (args.Length != 0) return;
}

if (args is ["--spectrum"])
{
    SpectrumChecks.Run();
    return;
}

if (args is ["--mp4", var track])
{
    await Mp4TrackChecks.Run(Path.GetFullPath(track));
    return;
}

if (args is ["--virtual"])
{
    VirtualTrackChecks.Run();
    return;
}

Check(AsioBufferPolicy.FirstSize(48000) == 32 && AsioBufferPolicy.FirstSize(192000) == 128,
    "ASIO rate scaling");
var timings = new NativeAudioStatus { CallbackCount = 50, CallbackCadenceMissCount = 1 };
Check(!AsioBufferPolicy.NeedsMargin(timings), "An isolated late interval is tolerated");
timings.CallbackCadenceMissCount = 3;
Check(AsioBufferPolicy.NeedsMargin(timings), "Repeated callback jitter");
timings = new NativeAudioStatus { BackendOverloadCount = 1 };
Check(AsioBufferPolicy.NeedsMargin(timings), "Driver overload");
timings = new NativeAudioStatus { CallbackDeadlineMissCount = 1 };
Check(AsioBufferPolicy.NeedsMargin(timings), "Callback over budget");
await WasapiPolicyChecks.RunAsync();

if (args is ["--calibration"])
{
    await CalibrationChecks.Run();
    return;
}

if (args is ["--bms"])
{
    BmsMixChecks.Run();
    return;
}

var engine = new NativeAudioEngine();
await using var session = new AudioSession(engine);
Check(NativeAudioEngine.IsAvailable, "Audio DLL or ABI unavailable.");
engine.SetMixVolumes(0, 0, 0);
if (args is ["--latency", _, _, _, ..] or ["--stability", _, _, _, _, ..])
{
    await LatencyProbe.Run(engine, args);
    return;
}
bool roundLatency = args is ["--round-latency", ..];
if (roundLatency && args.Length > 3 && args is not ["--round-latency", _, _, "--prefer-exclusive", _])
    throw new ArgumentException("--round-latency [hz [fps [--prefer-exclusive device-name]]]");
var devices = roundLatency ? Array.Empty<AudioDeviceInfo>() : await engine.GetOutputDevicesAsync();
foreach (var group in devices.GroupBy(device => device.Backend))
    Console.WriteLine($"{group.Key}: {string.Join(", ", group.Select(d => d.Name + (d.IsDefault ? " *" : "")))}");

string path = Path.Combine(Path.GetTempPath(), $"neko-{Guid.NewGuid():N}.wav");
try
{
    using (var wav = new BinaryWriter(File.Create(path)))
    {
        wav.Write("RIFF"u8);
        wav.Write(36 + 88200);
        wav.Write("WAVEfmt "u8);
        wav.Write(16);
        wav.Write((short)1);
        wav.Write((short)1);
        wav.Write(44100);
        wav.Write(88200);
        wav.Write((short)2);
        wav.Write((short)16);
        wav.Write("data"u8);
        wav.Write(88200);
        for (int i = 0; i < 44100; i++)
            wav.Write((short)(1000 * Math.Sin(i * 0.03)));
    }

    if (args is ["--exclusive-lifecycle", var device])
    {
        await ExclusiveLifecycleChecks.Run(session, engine, devices, device, path);
        return;
    }
    if (roundLatency)
    {
        await RoundLatencyProbe.Run(session, engine, path,
            args.Length >= 2 ? int.Parse(args[1]) : 0, args.Length >= 3 ? int.Parse(args[2]) : 0,
            args.Length == 5 ? args[4] : null);
        return;
    }
    using (var source = DecodedAudioSource.Open(path, outputSampleRate: 48000, startMilliseconds: 250))
    {
        var block = new float[1024];
        int frames = 0;
        int read;
        while ((read = source.Read(block)) > 0)
            frames += read / 2;
        Check(Math.Abs(frames - 36000) < 8 && source.SampleRate == 48000, $"Resampling: {frames}");
    }
    foreach (double speed in new[] { .1, .2, 3 })
    {
        using var source = DecodedAudioSource.Open(path, playbackRate: speed, outputSampleRate: 48000);
        var block = new float[2048];
        int frames = 0;
        int read;
        while ((read = source.Read(block)) > 0 && frames < 600000)
            frames += read / 2;
        Check(Math.Abs(frames * speed - 48000) < 480, $"Tempo {speed}x: {frames} frames");
    }
    using (var tail = DecodedAudioSource.Open(path, playbackRate: 1.5, outputSampleRate: 48000, startMilliseconds: 1850))
        Check(tail.StartMilliseconds == 1850 && tail.Read(new float[1024]) == 0, "Silent keysound tail after EOF");

    await engine.PrepareSamplesAsync([path]);
    Check(engine.TryGetPreparedSampleHandle(path, out var handle), "Prepare sample");
    foreach (var backend in new[] { AudioBackendKind.WasapiExclusive, AudioBackendKind.Asio })
    {
        try
        {
            await session.PlayAsync(new("", backend, "invalid-test-device", 48000, 128));
            throw new InvalidOperationException("Unexpected fallback");
        }
        catch (YokkoNeko.Windows.Audio.Native.NativeAudioException)
        {
            Check(!session.Snapshot.Status.IsRunning, "Endpoint leaked");
        }
    }

    if (args.Length == 0)
    {
        Console.WriteLine("Offline audio checks passed.");
        return;
    }

    if (args is ["--rates"])
    {
        foreach (double speed in new[] { .1, .2, 3 })
        {
            await session.PlayAsync(new(path, AudioBackendKind.SharedWasapi, null, 48000, 0, PlaybackRate: speed));
            await Task.Delay(120);
            var snapshot = session.Snapshot;
            var clock = snapshot.ClockCorrelation;
            Check(engine.PlaybackRate == speed && snapshot.Status.IsRunning && snapshot.Status.CallbackCount > 0 &&
                !snapshot.Status.HasUnderrun && clock.PresentedTimeMilliseconds > 0 &&
                engine.TryGetPlaybackTimeAtTimestamp(snapshot, clock.ObservationTimestamp, clock.TimestampFrequency, out var at) &&
                Math.Abs(at - clock.PresentedTimeMilliseconds * speed) < .01, $"Playback clock at {speed}x");
            Console.WriteLine($"Shared WASAPI {speed}x: {snapshot.PlaybackTimeMilliseconds:F1} ms chart time");
            await session.StopAsync();
        }
        return;
    }

    var mode = Enum.Parse<AudioBackendKind>(args[0], true);
    string? id = args.Length > 1 && args[1] != "-"
        ? devices.Single(d => d.Backend == mode && d.Name.Contains(args[1], StringComparison.OrdinalIgnoreCase)).Id
        : null;
    int rate = args.Length > 2 ? int.Parse(args[2]) : 48000;
    int expectedRate = (mode is AudioBackendKind.SharedWasapi or AudioBackendKind.WasapiExclusive) && rate == 0
        ? NativeWasapiDevices.SharedRate(id) : rate;
    using var start = new CancellationTokenSource();
    await session.PlayAsync(new(args.Length > 3 ? args[3] : path, mode, id, rate, 0), start.Token);
    start.Cancel();
    Check(engine.TriggerPreparedSample(handle, 0.5), "Trigger sample");
    await Task.Delay(180);
    var first = session.Snapshot;
    var status = first.Status;
    Console.WriteLine($"{status.ActiveBackend} running={status.IsRunning} exclusive={status.IsExclusive} " +
        $"{status.SampleRate}Hz buffer={status.BufferSize} period={status.DevicePeriodFrames} " +
        $"queue={status.SharedTargetFrames} restored={status.SharedMarginRestored} late={status.CallbackDeadlineMissCount} callbacks={status.CallbackCount} underruns={status.UnderrunCount} time={first.PlaybackTimeMilliseconds:F2}ms");
    Check(status.IsRunning && status.ActiveBackend == mode && status.SampleRate == expectedRate
        && status.IsExclusive == (mode != AudioBackendKind.SharedWasapi)
        && status.CallbackCount > 0 && first.PlaybackTimeMilliseconds is > 0 and < 800, "Endpoint clock");
    Check(!status.HasUnderrun, "PCM starvation");
    Check(engine.TryGetPlaybackTimeAtTimestamp(first, Stopwatch.GetTimestamp(), Stopwatch.Frequency, out _), "Timestamp");
    if (mode == AudioBackendKind.SharedWasapi)
    {
        await session.PauseAsync();
        Check(session.IsPaused && !engine.TryGetPlaybackTimeAtTimestamp(first, Stopwatch.GetTimestamp(),
            Stopwatch.Frequency, out _), "Stale input clock");
        await session.SeekAsync(400);
        await session.ResumeAsync();
        Check(session.Snapshot.PlaybackTimeMilliseconds is >= 399 and < 750 &&
            session.Snapshot.Status.SampleRate == expectedRate, "Resume after seek with requested output rate");
        try
        {
            await session.SwitchOutputAsync(AudioBackendKind.Asio, "invalid-test-device", 48000, 128);
            throw new InvalidOperationException("Unexpected switch");
        }
        catch (YokkoNeko.Windows.Audio.Native.NativeAudioException)
        {
            Check(session.Snapshot.Status is { IsRunning: true, ActiveBackend: AudioBackendKind.SharedWasapi },
                "Failed switch did not restore playback");
        }
    }
    await session.StopAsync();
    Console.WriteLine("Hardware smoke passed.");
}
finally
{
    await session.StopAsync();
    File.Delete(path);
}
