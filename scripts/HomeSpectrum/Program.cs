using NAudio.Dsp;
using NAudio.Vorbis;

// Bake one texture per menu loop. X is frequency, Y is playback time.
const int bands = 48, fps = 30, order = 12, size = 1 << order;
foreach (string track in new[] { "blue_signal", "waterfall" })
{
    using var file = new VorbisWaveReader($"game/assets/audio/{track}.ogg");
    int rate = file.WaveFormat.SampleRate, channels = file.WaveFormat.Channels;
    var pcm = new float[file.Length / sizeof(float)];
    int read = 0;
    while (read < pcm.Length)
    {
        int count = file.Read(pcm, read, pcm.Length - read);
        if (count == 0) break;
        read += count;
    }
    var mono = new float[read / channels + size];
    for (int i = 0; i < read; i++)
        mono[size / 2 + i / channels] += pcm[i] / channels;

    // Logarithmic bands with at least one FFT bin per band in the bass.
    var edges = new int[bands + 1];
    for (int b = 0; b <= bands; b++)
    {
        double hz = 30 + 100 * (Math.Pow(121, (double)b / bands) - 1);
        edges[b] = Math.Max(b == 0 ? 1 : edges[b - 1] + 1, (int)Math.Round(hz * size / rate));
    }
    int frames = (int)Math.Ceiling((double)read / channels / rate * fps);
    var data = new byte[frames * bands];
    var fft = new Complex[size];
    var window = Enumerable.Range(0, size).Select(i => (float)FastFourierTransform.HannWindow(i, size)).ToArray();
    for (int frame = 0; frame < frames; frame++)
    {
        int start = frame * rate / fps;
        for (int i = 0; i < size; i++)
            fft[i] = new Complex { X = mono[start + i] * window[i] };
        FastFourierTransform.FFT(true, order, fft);
        for (int b = 0; b < bands; b++)
        {
            double power = 0;
            for (int i = edges[b]; i < edges[b + 1]; i++)
                power += fft[i].X * fft[i].X + fft[i].Y * fft[i].Y;
            double db = 10 * Math.Log10(power + 1e-12) + 12.0 * b / bands;
            int index = frame * bands + b;
            double level = Math.Clamp((db + 72) / 52, 0, 1);
            // Fast transients, ~140 ms release. Seeking gets the same decay as playback.
            double previous = frame == 0 ? 0 : data[index - bands];
            data[index] = (byte)Math.Round(Math.Max(255 * level, previous * 0.79));
        }
    }
    File.WriteAllText($"game/pages/home/spectrum/{track}.tres", $$"""
        [gd_resource type="ImageTexture" format=3]

        [sub_resource type="Image" id="bands"]
        data = {
        "data": PackedByteArray("{{Convert.ToBase64String(data)}}"),
        "format": "Red8",
        "height": {{frames}},
        "mipmaps": false,
        "width": {{bands}}
        }

        [resource]
        image = SubResource("bands")

        """);
}
