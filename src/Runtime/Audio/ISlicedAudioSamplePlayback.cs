namespace YokkoNeko.Runtime.Audio;

public readonly record struct AudioSliceRequest(string Path, double StartMs, double EndMs);

// Append decoded pieces before starting the transport. A new PrepareSamplesAsync
// invalidates both whole-file and slice handles, including on a mid-round skin change.
public interface ISlicedAudioSamplePlayback
{
    ValueTask<PreparedAudioSampleHandle?[]> PrepareSlicesAsync(AudioSliceRequest[] requests, CancellationToken token);
}
