using System.Buffers;

namespace YokkoNeko.Windows.Audio.Decoding;

internal static class SlicedSamples
{
    public static int[] Append(List<DecodedAudioSample> samples, AudioSliceRequest[] requests, long bytes, CancellationToken token)
    {
        var slots = new int[requests.Length];
        Array.Fill(slots, -1);
        var unique = new Dictionary<AudioSliceRequest, int>();
        foreach (var group in requests.Distinct().GroupBy(q => q.Path, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            var pieces = group.ToArray();
            var buffers = new ArrayBufferWriter<float>?[pieces.Length];
            // Native one-shot handles allow at most sixty seconds per individual hit.
            var ranges = pieces.Select(p => p with { EndMs = Math.Min(p.EndMs, p.StartMs + 60_000) }).ToArray();
            SampleRanges.Read(group.Key, ranges, (id, _, block, at, count) =>
            {
                if ((bytes -= count * sizeof(float)) < 0)
                    throw new InvalidDataException("issue.bmson.slices");
                var pcm = buffers[id] ??= new ArrayBufferWriter<float>(count);
                pcm.Write(block.AsSpan(at, count));
            }, token);
            for (int i = 0; i < pieces.Length; i++)
            {
                if (buffers[i] is not { WrittenCount: > 0 } pcm) continue;
                unique[pieces[i]] = samples.Count;
                samples.Add(new(SampleRanges.Rate, pcm.WrittenSpan.ToArray()));
                buffers[i] = null;
            }
        }
        for (int i = 0; i < requests.Length; i++) slots[i] = unique.GetValueOrDefault(requests[i], -1);
        return slots;
    }
}
