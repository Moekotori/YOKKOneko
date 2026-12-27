namespace YokkoNeko.Windows.Audio.Decoding;

// One forward decode per stem. Intersect half-open slices with the current
// stereo block, including overlapping restarts, without scanning all notes.
internal static class SampleRanges
{
    internal const int Rate = 48000;
    private readonly record struct Range(int Id, int First, int End);

    public static bool Read(string path, IReadOnlyList<AudioSliceRequest> requests, Action<int, int, float[], int, int> emit,
        CancellationToken token)
    {
        using var source = Open(path);
        if (source == null) return false;
        var ranges = new Range[requests.Count];
        for (int i = 0; i < ranges.Length; i++)
            ranges[i] = new(i, Position(requests[i].StartMs), Position(requests[i].EndMs));
        Array.Sort(ranges, static (a, b) => a.First.CompareTo(b.First));
        var buffer = new float[8192];
        var active = new List<Range>();
        int offset = 0, next = 0;
        bool decoded = false;
        while (next < ranges.Length || active.Count != 0)
        {
            token.ThrowIfCancellationRequested();
            int read = source.Read(buffer);
            if (read <= 0) break;
            if (offset + read > Rate * 2 * 600) throw new InvalidDataException("issue.bms.duration");
            while (next < ranges.Length && ranges[next].First < offset + read)
                active.Add(ranges[next++]);
            int keep = 0;
            for (int i = 0; i < active.Count; i++)
            {
                var range = active[i];
                int first = Math.Max(offset, range.First);
                int length = Math.Min(offset + read, range.End) - first;
                if (length > 0)
                {
                    emit(range.Id, first - range.First, buffer, first - offset, length);
                    decoded = true;
                }
                if (range.End > offset + read) active[keep++] = range;
            }
            active.RemoveRange(keep, active.Count - keep);
            offset += read;
        }
        return decoded;
    }

    private static int Position(double ms) => ms >= 600000 ? int.MaxValue : 2 * (int)Math.Round(ms * Rate / 1000);

    private static DecodedAudioSource? Open(string path)
    {
        try { return DecodedAudioSource.Open(path, outputSampleRate: Rate); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
