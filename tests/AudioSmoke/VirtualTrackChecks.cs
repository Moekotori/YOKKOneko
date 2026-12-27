using YokkoNeko.Windows.Audio.Decoding;

internal static class VirtualTrackChecks
{
    public static void Run()
    {
        const int duration = 1_000_000_499;
        float[] samples = new float[4096];
        foreach (int start in new[] { 0, 400_000_000, duration - 1000 })
        {
            using var track = DecodedAudioSource.Open(null, outputSampleRate: 48000,
                startMilliseconds: start, virtualDurationMs: duration, dynamicPlaybackRate: true);
            Array.Fill(samples, 1);
            track.SetPlaybackRate(1.5);
            if (Math.Abs(track.TotalTime.TotalMilliseconds - duration) > .1 ||
                Math.Abs(track.StartMilliseconds - start) > .1 || track.Read(samples) != samples.Length ||
                samples.Any(value => value != 0))
                throw new Exception($"Virtual track at {start} ms, origin {track.StartMilliseconds}");
        }
        using var end = DecodedAudioSource.Open(null, outputSampleRate: 48000,
            startMilliseconds: duration - 10, virtualDurationMs: duration);
        if (end.Read(samples) != 960 || end.Read(samples) != 0)
            throw new Exception("Virtual track must finish at the requested frame");
        Console.WriteLine("PASS: virtual track silence, speed, long seeks and final frame");
    }
}
