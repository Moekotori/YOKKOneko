using YokkoNeko.Core;
using System.Runtime.CompilerServices;
using YokkoNeko.Windows.Audio.Decoding;
using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

internal sealed class NativeSampleBank
{
    private static readonly long maximumPreparedSampleBytes = (NativeOutputDevices.Mobile ? 64L : 256L) * 1024 * 1024;
    private readonly object preparedSampleOwner = new();
    private PreparedSampleSet preparedSampleSet = PreparedSampleSet.Empty;
    private ActiveSampleSet? activeSampleSet;
    private int preparedSampleGeneration;

    // Prepare, activate and clear are serialized by the engine's lifecycle semaphore.
    // Trigger paths read published snapshots without taking that semaphore.
    internal async ValueTask PrepareAsync(IReadOnlyCollection<string> samplePaths, CancellationToken cancellationToken)
    {
        int generation = nextPreparedSampleGeneration();
        Volatile.Write(
            ref preparedSampleSet,
            PreparedSampleSet.EmptyFor(generation));
        Volatile.Write(ref activeSampleSet, null);
        var samples = new List<DecodedAudioSample>();
        var slotsByPath = new Dictionary<string, int>(
            StringComparer.OrdinalIgnoreCase);
        long preparedBytes = 0;

        foreach (string path in samplePaths
                     .Where(static path => !string.IsNullOrWhiteSpace(path))
                     .Select(Path.GetFullPath)
                     .Where(File.Exists)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                DecodedAudioSample sample = await Task.Run(
                    () => DecodedAudioSample.Decode(path),
                    cancellationToken).ConfigureAwait(false);
                long sampleBytes =
                    (long)sample.Samples.Length * sizeof(float);
                if (preparedBytes > maximumPreparedSampleBytes - sampleBytes)
                    break;

                slotsByPath.Add(path, samples.Count);
                samples.Add(sample);
                preparedBytes += sampleBytes;
            }
            catch (Exception exception)
                when (exception is not OperationCanceledException)
            {
                // A missing, corrupt, or unsupported optional keysound must
                // not prevent the backing track from starting.
            }
        }

        Volatile.Write(
            ref preparedSampleSet,
            new PreparedSampleSet(
                generation,
                slotsByPath,
                samples.ToArray()));
    }

    internal PreparedAudioSampleHandle?[] AppendSlices(AudioSliceRequest[] requests, CancellationToken token)
    {
        var bank = Volatile.Read(ref preparedSampleSet);
        var samples = new List<DecodedAudioSample>(bank.Samples);
        long bytes = maximumPreparedSampleBytes - samples.Sum(s => (long)s.Samples.Length * sizeof(float));
        var slots = SlicedSamples.Append(samples, requests, bytes, token);
        var handles = new PreparedAudioSampleHandle?[slots.Length];
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] >= 0) handles[i] = new PreparedAudioSampleHandle(preparedSampleOwner, bank.Generation, slots[i]);
        Volatile.Write(ref preparedSampleSet, new PreparedSampleSet(bank.Generation, bank.SlotsByPath, samples.ToArray()));
        return handles;
    }

    internal void Activate(NativeAudioCore core, int sampleRate, CancellationToken cancellationToken)
    {
        PreparedSampleSet prepared = Volatile.Read(ref preparedSampleSet);
        var sampleIds = new uint[prepared.Samples.Length];
        long outputBytes = 0;
        for (int slot = 0; slot < prepared.Samples.Length; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DecodedAudioSample sample = prepared.Samples[slot];
            float[] pcm = sample.GetSamplesAt(sampleRate);
            outputBytes += (long)pcm.Length * sizeof(float);
            if (outputBytes > maximumPreparedSampleBytes)
                throw new InvalidDataException(Issue.With("issue.audio.bank_size", $"{maximumPreparedSampleBytes / (1024 * 1024)}"));
            sampleIds[slot] = core.RegisterSample(pcm);
        }
        Volatile.Write(
            ref activeSampleSet,
            new ActiveSampleSet(prepared.Generation, core, sampleIds));
    }

    internal void Deactivate() => Volatile.Write(ref activeSampleSet, null);

    internal void Clear()
    {
        Deactivate();
        Volatile.Write(ref preparedSampleSet, PreparedSampleSet.EmptyFor(nextPreparedSampleGeneration()));
    }

    internal bool TryGetPreparedSampleHandle(
        string samplePath,
        out PreparedAudioSampleHandle handle)
    {
        handle = default;
        if (string.IsNullOrWhiteSpace(samplePath))
            return false;

        string path;
        try
        {
            path = Path.GetFullPath(samplePath);
        }
        catch
        {
            return false;
        }

        PreparedSampleSet prepared = Volatile.Read(ref preparedSampleSet);
        if (!prepared.SlotsByPath.TryGetValue(path, out int slot))
            return false;

        handle = new PreparedAudioSampleHandle(
            preparedSampleOwner,
            prepared.Generation,
            slot);
        return true;
    }

    internal bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain)
    {
        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return false;
        }

        try
        {
            return current.TriggerSample(sampleId, (float)gain);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    internal bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain,
        AudioSampleBus bus)
    {
        if (bus == AudioSampleBus.HitSound)
            return TriggerPreparedSample(handle, gain);
        if (bus != AudioSampleBus.Music)
            return false;

        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return false;
        }

        try
        {
            return current.TriggerMusicSample(sampleId, (float)gain);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return false;
        }
    }

    internal bool TriggerPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain,
        long captureTimestamp,
        long timestampFrequency,
        out ulong traceId)
    {
        traceId = 0;
        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return false;
        }

        try
        {
            return current.TriggerSampleTraced(
                sampleId,
                (float)gain,
                captureTimestamp,
                timestampFrequency,
                out traceId);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            traceId = 0;
            return false;
        }
    }

    internal uint StartLoopingPreparedSample(
        PreparedAudioSampleHandle handle,
        double gain)
    {
        if (!tryGetActiveSample(
                handle,
                gain,
                out NativeAudioCore? current,
                out uint sampleId)
            || current is null)
        {
            return 0;
        }

        try
        {
            return current.StartLoopingSample(sampleId, (float)gain);
        }
        catch (Exception exception)
            when (exception is ObjectDisposedException or NativeAudioException)
        {
            return 0;
        }
    }

    // The warmup uses an invalid handle. Inline the valid handle's slot and
    // generation reads too, without queueing a sound during startup.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool tryGetActiveSample(
        PreparedAudioSampleHandle handle,
        double gain,
        out NativeAudioCore? current,
        out uint sampleId)
    {
        current = null;
        sampleId = 0;
        if (!handle.BelongsTo(preparedSampleOwner)
            || !double.IsFinite(gain)
            || gain is < 0 or > 1)
        {
            return false;
        }

        ActiveSampleSet? active = Volatile.Read(ref activeSampleSet);
        if (active is null
            || active.Generation != handle.Generation
            || (uint)handle.Slot >= active.SampleIds.Length)
        {
            return false;
        }

        current = active.Core;
        sampleId = active.SampleIds[handle.Slot];
        return sampleId != 0;
    }

    private int nextPreparedSampleGeneration()
    {
        int generation = unchecked(++preparedSampleGeneration);
        if (generation == 0)
            generation = ++preparedSampleGeneration;
        return generation;
    }

    private sealed class PreparedSampleSet
    {
        internal static PreparedSampleSet Empty { get; } = EmptyFor(0);

        internal PreparedSampleSet(
            int generation,
            Dictionary<string, int> slotsByPath,
            DecodedAudioSample[] samples)
        {
            Generation = generation;
            SlotsByPath = slotsByPath;
            Samples = samples;
        }

        internal int Generation { get; }

        internal Dictionary<string, int> SlotsByPath { get; }

        internal DecodedAudioSample[] Samples { get; }

        internal static PreparedSampleSet EmptyFor(int generation) =>
            new(
                generation,
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                []);
    }

    private sealed record ActiveSampleSet(
        int Generation,
        NativeAudioCore Core,
        uint[] SampleIds);
}
