using NAudio.Wave;
using YokkoNeko.Core.Play;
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
            Console.WriteLine("PASS: BMS 48 kHz stereo mix, simultaneous events, preview-only key and seek");
        }
        finally { File.Delete(sample); }
    }
}
