using YokkoNeko.Core;
using NAudio.Vorbis;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using NLayer.NAudioSupport;
using SoundTouch.Net.NAudioSupport;

namespace YokkoNeko.Windows.Audio.Decoding;

internal sealed class DecodedAudioSource : IDisposable
{
    private readonly WaveStream stream;
    private readonly int outputSampleRate;
    private readonly ISampleProvider stereoProvider;
    private readonly SoundTouchWaveProvider? rateProvider;
    private readonly AudioPitchMode pitchMode;
    private readonly double? fixedFrequencyScale;
    private readonly object processingLock = new();

    private DecodedAudioSource(
        WaveStream stream,
        int outputSampleRate,
        ISampleProvider stereoProvider,
        SoundTouchWaveProvider? rateProvider,
        AudioPitchMode pitchMode,
        double? fixedFrequencyScale)
    {
        this.stream = stream;
        this.outputSampleRate = outputSampleRate;
        this.stereoProvider = stereoProvider;
        this.rateProvider = rateProvider;
        this.pitchMode = pitchMode;
        this.fixedFrequencyScale = fixedFrequencyScale;
    }

    // SoundTouch may advertise a rate-adjusted format. Its frame count
    // already includes tempo changes, so the endpoint stays at the mix rate.
    internal int SampleRate => outputSampleRate;
    internal TimeSpan TotalTime => stream.TotalTime;
    internal double StartMilliseconds { get; private init; }
    private bool PastEnd { get; init; }

    internal int Read(float[] samples)
    {
        if (PastEnd) return 0;
        lock (processingLock)
            return stereoProvider.Read(samples, 0, samples.Length);
    }

    internal void SetPlaybackRate(double playbackRate)
    {
        if (!AudioEngineStartRequest.SupportsRate(playbackRate))
        {
            throw new ArgumentOutOfRangeException(nameof(playbackRate), AudioEngineStartRequest.RateError);
        }

        lock (processingLock)
        {
            if (rateProvider == null)
            {
                if (Math.Abs(playbackRate - 1) > 0.000001)
                {
                    throw new InvalidOperationException(
                        "issue.audio.decoder_rate");
                }
                return;
            }

            applyRateAdjustments(
                rateProvider,
                playbackRate,
                pitchMode,
                fixedFrequencyScale);
        }
    }

    internal static DecodedAudioSource Calibration(int rate, float[] stereoClick)
    {
        var pulses = new CalibrationStream(rate, stereoClick);
        return new(pulses, rate, pulses.ToSampleProvider(), null, AudioPitchMode.Preserve, null);
    }

    internal static DecodedAudioSource Open(
        string? audioPath,
        double playbackRate = 1,
        AudioPitchMode pitchMode = AudioPitchMode.Preserve,
        bool dynamicPlaybackRate = false,
        double? fixedFrequencyScale = null,
        int outputSampleRate = 0,
        double startMilliseconds = 0,
        int virtualDurationMs = 0)
    {
        if (!AudioEngineStartRequest.SupportsRate(playbackRate))
        {
            throw new ArgumentOutOfRangeException(nameof(playbackRate), AudioEngineStartRequest.RateError);
        }
        if (fixedFrequencyScale is double frequency
            && (!double.IsFinite(frequency)
                || frequency is < 0.25 or > 4))
        {
            throw new ArgumentOutOfRangeException(
                nameof(fixedFrequencyScale), "issue.audio.frequency");
        }

        string extension = Path.GetExtension(audioPath) ?? "";
        WaveStream stream;
        ISampleProvider samples;

        if (audioPath == null && virtualDurationMs > 0)
        {
            stream = new VirtualTrackStream(outputSampleRate > 0 ? outputSampleRate : 48000, virtualDurationMs);
            samples = stream.ToSampleProvider();
        }
        else if (audioPath == null) throw new ArgumentNullException(nameof(audioPath));
        else if (string.Equals(extension, ".ogg", StringComparison.OrdinalIgnoreCase))
        {
            var vorbis = new VorbisWaveReader(audioPath);
            stream = vorbis;
            samples = vorbis.ToSampleProvider();
        }
        else if (string.Equals(extension, ".mp3", StringComparison.OrdinalIgnoreCase))
        {
            var mp3 = new GaplessMpegWaveStream(audioPath);
            stream = mp3;
            samples = mp3.ToSampleProvider();
        }
        else if (string.Equals(extension, ".wav", StringComparison.OrdinalIgnoreCase))
        {
            var wave = new WaveFileReader(audioPath);
            stream = wave;
            samples = wave.ToSampleProvider();
        }
#if WINDOWS_MEDIA_FOUNDATION
        else if (OperatingSystem.IsWindows() && extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase)
            && Path.IsPathFullyQualified(audioPath) && File.Exists(audioPath))
        {
            // Only decode the audio stream, on the same MTA workers as the other
            // formats. Seek before recording the playback clock origin.
            stream = new MediaFoundationReader(audioPath, new MediaFoundationReader.MediaFoundationReaderSettings
            {
                SingleReaderObject = true,
                RepositionInRead = false
            });
            try { samples = stream.ToSampleProvider(); }
            catch { stream.Dispose(); throw; }
        }
#endif
        else
        {
            throw new NotSupportedException(
                Issue.With("issue.audio.extension", extension));
        }

        try
        {
            // A chart can continue with only keysounds after its backing track.
            // Resuming there must preserve the requested clock origin and must
            // not seek a decoder to an approximate last frame and replay it.
            bool pastEnd = startMilliseconds > 0 && startMilliseconds >= stream.TotalTime.TotalMilliseconds;
            if (startMilliseconds > 0 && !pastEnd)
                stream.CurrentTime = TimeSpan.FromMilliseconds(startMilliseconds);
            if (outputSampleRate == 0)
                outputSampleRate = stream.WaveFormat.SampleRate;
            ISampleProvider stereo = samples.WaveFormat.Channels switch
            {
                1 => new MonoToStereoSampleProvider(samples),
                2 => samples,
                _ => new FirstTwoChannelsSampleProvider(samples),
            };
            if (outputSampleRate != stereo.WaveFormat.SampleRate)
                stereo = new WdlResamplingSampleProvider(stereo, outputSampleRate);
            SoundTouchWaveProvider? rateProvider = null;
            if (dynamicPlaybackRate
                || Math.Abs(playbackRate - 1) > 0.000001
                || fixedFrequencyScale is double fixedFrequency
                && Math.Abs(fixedFrequency - 1) > 0.000001)
            {
                rateProvider = new SoundTouchWaveProvider(
                    stereo.ToWaveProvider());
                applyRateAdjustments(
                    rateProvider,
                    playbackRate,
                    pitchMode,
                    fixedFrequencyScale);

                stereo = rateProvider.ToSampleProvider();
            }

            return new DecodedAudioSource(
                stream,
                outputSampleRate,
                stereo,
                rateProvider,
                pitchMode,
                fixedFrequencyScale)
            {
                StartMilliseconds = pastEnd ? startMilliseconds : stream.CurrentTime.TotalMilliseconds,
                PastEnd = pastEnd
            };
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public void Dispose()
        => stream.Dispose();

    private static void applyRateAdjustments(
        SoundTouchWaveProvider provider,
        double playbackRate,
        AudioPitchMode pitchMode,
        double? fixedFrequencyScale)
    {
        if (fixedFrequencyScale is double frequency)
        {
            // Mirrors lazer Daycore/Nightcore: frequency remains at the Mod's
            // default while tempo completes the configured total speed.
            provider.Rate = frequency;
            provider.Tempo = playbackRate / frequency;
        }
        else if (pitchMode == AudioPitchMode.ScaleWithRate)
        {
            provider.Tempo = 1;
            provider.Rate = playbackRate;
        }
        else
        {
            provider.Rate = 1;
            provider.Tempo = playbackRate;
        }
    }

    private sealed class GaplessMpegWaveStream : WaveStream
    {
        // ISO Layer III synthesis contributes 529 samples in addition to the
        // encoder delay recorded in a Xing/LAME-style gapless tag.
        private const int layer_3_decoder_delay = 529;

        private readonly FileStream input;
        private readonly Mp3FileReaderBase source;
        private readonly long startTrimBytes;
        private readonly long logicalLength;
        private long logicalPosition;

        internal GaplessMpegWaveStream(string path)
        {
            input = File.OpenRead(path);
            try
            {
                // Probe and index the very same frames. Passing a stream also
                // prevents NAudio from reopening the file and loading the tag.
                long start = Id3Header.AudioStart(input);
                input.Position = start;
                var gapless = readGaplessInfo(input);
                input.Position = start;
                source = new Mp3FileReaderBase(input, static format => new Mp3FrameDecompressor(format));
                WaveFormat = source.WaveFormat;

                int decoderDelay = gapless.HasValue ? layer_3_decoder_delay : 0;
                long startTrimFrames = gapless.EncoderDelayFrames + decoderDelay;
                long endTrimFrames = Math.Max(0, gapless.EncoderPaddingFrames - decoderDelay);
                startTrimBytes = startTrimFrames * WaveFormat.BlockAlign;
                long endTrimBytes = endTrimFrames * WaveFormat.BlockAlign;
                logicalLength = Math.Max(0, source.Length - startTrimBytes - endTrimBytes);
                Position = 0;
            }
            catch
            {
                source?.Dispose();
                input.Dispose();
                throw;
            }
        }

        public override WaveFormat WaveFormat { get; }

        public override long Length => logicalLength;

        public override long Position
        {
            get => logicalPosition;
            set
            {
                long aligned = Math.Clamp(value, 0, Length);
                aligned -= aligned % WaveFormat.BlockAlign;
                source.Position = startTrimBytes + aligned;
                logicalPosition = aligned;
            }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            long remaining = Length - logicalPosition;
            int requested = (int)Math.Min(count, remaining);
            requested -= requested % WaveFormat.BlockAlign;
            if (requested <= 0)
                return 0;

            int read = source.Read(buffer, offset, requested);
            logicalPosition += read;
            return read;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { source.Dispose(); }
                finally { input.Dispose(); }
            }

            base.Dispose(disposing);
        }

        private static Mp3GaplessInfo readGaplessInfo(Stream stream)
        {
            Mp3Frame? frame = Mp3Frame.LoadFromStream(stream);
            if (frame?.RawData == null
                || frame.MpegLayer != MpegLayer.Layer3)
                return default;

            byte[] data = frame.RawData;
            int sideInfoSize = frame.MpegVersion switch
            {
                MpegVersion.Version1 when frame.ChannelMode == ChannelMode.Mono
                    => 17,
                MpegVersion.Version1 => 32,
                _ when frame.ChannelMode == ChannelMode.Mono => 9,
                _ => 17,
            };
            int cursor = 4 + (frame.CrcPresent ? 2 : 0) + sideInfoSize;
            if (!matches(data, cursor, "Xing")
                && !matches(data, cursor, "Info"))
                return default;

            cursor += 4;
            if (!tryReadBigEndianInt32(data, ref cursor, out int flags))
                return default;
            if ((flags & 0x1) != 0)
                cursor += 4;
            if ((flags & 0x2) != 0)
                cursor += 4;
            if ((flags & 0x4) != 0)
                cursor += 100;
            if ((flags & 0x8) != 0)
                cursor += 4;

            // LAME and Lavc both place the packed delay/padding values at
            // bytes 21-23 of their 36-byte encoder tag.
            if (cursor < 0 || cursor + 24 > data.Length)
                return default;
            if (!matches(data, cursor, "LAME")
                && !matches(data, cursor, "Lavc"))
                return default;

            int encoderDelay =
                (data[cursor + 21] << 4) | (data[cursor + 22] >> 4);
            int encoderPadding =
                ((data[cursor + 22] & 0x0f) << 8) | data[cursor + 23];
            return encoderDelay == 0 && encoderPadding == 0
                ? default
                : new Mp3GaplessInfo(encoderDelay, encoderPadding);
        }

        private static bool matches(byte[] data, int offset, string value)
        {
            if (offset < 0 || offset + value.Length > data.Length)
                return false;

            for (int index = 0; index < value.Length; index++)
            {
                if (data[offset + index] != value[index])
                    return false;
            }

            return true;
        }

        private static bool tryReadBigEndianInt32(
            byte[] data,
            ref int offset,
            out int value)
        {
            if (offset < 0 || offset + 4 > data.Length)
            {
                value = 0;
                return false;
            }

            value =
                data[offset] << 24
                | data[offset + 1] << 16
                | data[offset + 2] << 8
                | data[offset + 3];
            offset += 4;
            return true;
        }

        private readonly record struct Mp3GaplessInfo(
            int EncoderDelayFrames,
            int EncoderPaddingFrames)
        {
            internal bool HasValue =>
                EncoderDelayFrames > 0 || EncoderPaddingFrames > 0;
        }
    }

    private sealed class FirstTwoChannelsSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider source;
        private float[] scratch = [];

        internal FirstTwoChannelsSampleProvider(ISampleProvider source)
        {
            this.source = source;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(
                source.WaveFormat.SampleRate,
                2);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            int requestedFrames = count / 2;
            int requestedSourceSamples =
                requestedFrames * source.WaveFormat.Channels;
            if (scratch.Length < requestedSourceSamples)
                scratch = new float[requestedSourceSamples];

            int sourceSamples = source.Read(
                scratch,
                0,
                requestedSourceSamples);
            int frames = sourceSamples / source.WaveFormat.Channels;
            for (int frame = 0; frame < frames; frame++)
            {
                int sourceOffset = frame * source.WaveFormat.Channels;
                int targetOffset = offset + frame * 2;
                buffer[targetOffset] = scratch[sourceOffset];
                buffer[targetOffset + 1] = scratch[sourceOffset + 1];
            }

            return frames * 2;
        }
    }
}
