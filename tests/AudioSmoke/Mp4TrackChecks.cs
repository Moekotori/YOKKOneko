using YokkoNeko.Windows.Audio.Decoding;

// Read a short section without opening an output endpoint or writing PCM to disk.
internal static class Mp4TrackChecks
{
    public static async Task Run(string path)
    {
        foreach (int start in new[] { 0, 1234 })
        {
            using var decoder = await Task.Run(() => DecodedAudioSource.Open(path, outputSampleRate: 48000,
                startMilliseconds: start, dynamicPlaybackRate: true));
            var block = new float[4096];
            int count = await Task.Run(() => decoder.Read(block));
            if (count <= 0 || count % 2 != 0 || block.Any(value => !float.IsFinite(value)) ||
                decoder.SampleRate != 48000 || Math.Abs(decoder.StartMilliseconds - start) > 1)
                throw new Exception($"MP4 audio at {start} ms, decoder origin {decoder.StartMilliseconds}, samples {count}");
        }
        Console.WriteLine("PASS: offline MP4 audio decode, resampling and seek");
    }
}
