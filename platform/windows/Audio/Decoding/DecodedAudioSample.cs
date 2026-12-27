using YokkoNeko.Core;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace YokkoNeko.Windows.Audio.Decoding;

internal sealed class DecodedAudioSample
{
    private const int channels = 2;
    private const int readBlockSamples = 8192;
    private const int maximumDurationSeconds = 60;

    internal DecodedAudioSample(int sampleRate, float[] samples)
    {
        SampleRate = sampleRate;
        Samples = samples;
    }

    internal int SampleRate { get; }

    internal float[] Samples { get; }

    internal static DecodedAudioSample Decode(string path)
    {
        using DecodedAudioSource source = DecodedAudioSource.Open(path);
        int maximumSamples =
            checked(source.SampleRate * channels * maximumDurationSeconds);
        var decoded = new List<float>(Math.Min(
            maximumSamples,
            Math.Max(readBlockSamples, (int)Math.Min(
                int.MaxValue,
                source.TotalTime.TotalSeconds
                * source.SampleRate
                * channels))));
        var buffer = new float[readBlockSamples];

        while (true)
        {
            int read = source.Read(buffer);
            if (read == 0)
                break;
            if (decoded.Count > maximumSamples - read)
            {
                throw new InvalidDataException(
                    Issue.With("issue.audio.keysound_duration", path, $"{maximumDurationSeconds}"));
            }

            for (int index = 0; index < read; index++)
                decoded.Add(buffer[index]);
        }

        if (decoded.Count == 0)
            throw new InvalidDataException(Issue.With("issue.audio.keysound_empty", path));

        return new DecodedAudioSample(source.SampleRate, decoded.ToArray());
    }

    internal float[] GetSamplesAt(
        int targetSampleRate,
        double playbackRate = 1)
    {
        if (!double.IsFinite(playbackRate)
            || playbackRate is < 0.25 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(playbackRate), Issue.With("issue.audio.rate", "0.25", "4"));
        }

        if (targetSampleRate == SampleRate && playbackRate == 1)
            return Samples;

        int ratedSourceSampleRate = checked(
            (int)Math.Round(SampleRate * playbackRate));
        var provider = new ArraySampleProvider(
            Samples,
            ratedSourceSampleRate);
        var resampler = new WdlResamplingSampleProvider(
            provider,
            targetSampleRate);
        int estimatedSamples = checked(
            (int)Math.Ceiling(
                Samples.Length
                * (double)targetSampleRate
                / ratedSourceSampleRate));
        var output = new List<float>(estimatedSamples + readBlockSamples);
        var buffer = new float[readBlockSamples];

        while (true)
        {
            int read = resampler.Read(buffer, 0, buffer.Length);
            if (read == 0)
                break;

            for (int index = 0; index < read; index++)
                output.Add(buffer[index]);
        }

        return output.ToArray();
    }

    private sealed class ArraySampleProvider : ISampleProvider
    {
        private readonly float[] samples;
        private int position;

        internal ArraySampleProvider(float[] samples, int sampleRate)
        {
            this.samples = samples;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(
                sampleRate,
                channels);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            int available = Math.Min(count, samples.Length - position);
            Array.Copy(samples, position, buffer, offset, available);
            position += available;
            return available;
        }
    }
}
