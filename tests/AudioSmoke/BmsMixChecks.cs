using NAudio.Wave;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Windows.Audio.Decoding;

internal static class BmsMixChecks
{
    public static void Run()
    {
        string sample = Path.Combine(Path.GetTempPath(), $"neko-{Guid.NewGuid():N}.wav");
        try
        {
            using (var writer = new WaveFileWriter(sample, new WaveFormat(48000, 16, 1)))
                writer.WriteSamples(new short[] { 4096, 0, 0, 0 }, 0, 4);
            var chart = new PlayChart(4, [new Note(0, 750, 750) { Sample = new() { Layer = 1 } }],
                samples: new([sample], [new(0, 100, 0, 1)], [new(0, 1), new(500, 1), new(500, 1)]));
            foreach (bool preview in new[] { false, true })
            {
                using var wave = new MemoryStream();
                BmsMix.Render(chart, [sample], wave, preview, default);
                wave.Position = 0;
                using var reader = new WaveFileReader(wave);
                foreach (var (ms, expected) in new[] { (0, 4096), (499, 0), (500, 8192), (750, preview ? 4096 : 0) })
                {
                    reader.CurrentTime = TimeSpan.FromMilliseconds(ms);
                    var frame = reader.ReadNextSampleFrame();
                    if (frame.Length != 2 || frame[0] != expected / 32768f || frame[1] != frame[0])
                        throw new InvalidDataException($"BMS mix at {ms} ms, preview={preview}");
                }
            }
            Slices(sample);
            Console.WriteLine("PASS: BMS mix, BMSON key and backing slices, simultaneous events, preview and seek");
        }
        finally { File.Delete(sample); }
    }

    private static void Slices(string path)
    {
        var pcm = new short[48000];
        pcm[0] = 1024;
        pcm[12000] = 2048;
        pcm[24000] = 4096;
        using (var writer = new WaveFileWriter(path, new WaveFormat(48000, 16, 1)))
            writer.WriteSamples(pcm, 0, pcm.Length);
        var pieces = new List<DecodedAudioSample>();
        AudioSliceRequest[] ranges = [new(path, 0, 250), new(path, 250, 500), new(path, 250, 500),
            new(path, 500, double.PositiveInfinity)];
        var slots = SlicedSamples.Append(pieces, ranges, 1 << 20, default);
        if (pieces.Count != 3 || slots[1] != slots[2] || pieces[slots[1]].Samples.Length != 24000 ||
            pieces[slots[1]].Samples[0] != 2048 / 32768f || pieces[slots[3]].Samples[0] != 4096 / 32768f)
            throw new InvalidDataException("BMSON prepared stereo slices");
        var samples = new ChartSamples([path], [new(0, 100, 0, 1, 1), new(0, 100, 0, 1, 2),
            new(0, 100, 2, 1, 3)], [new(0, 1)])
            { Slices = [new(0, 0, 250), new(0, 250, 500), new(0, 500, double.PositiveInfinity)] };
        var chart = new PlayChart(4, [new Note(0, 500, 500) { Sample = new() { Layer = 3 } },
            new Note(1, 500, 500) { Sample = new() { Layer = 2 } }], samples: samples);
        foreach (bool preview in new[] { false, true })
        {
            using var wave = new MemoryStream();
            BmsMix.Render(chart, [path], wave, preview, default);
            wave.Position = 0;
            using var reader = new WaveFileReader(wave);
            foreach (var (ms, expected) in new[] { (0, 1024), (250, 0), (500, preview ? 6144 : 0) })
            {
                reader.CurrentTime = TimeSpan.FromMilliseconds(ms);
                if (reader.ReadNextSampleFrame()[0] != expected / 32768f)
                    throw new InvalidDataException($"BMSON slice mix {ms}, preview={preview}");
            }
        }
    }
}
