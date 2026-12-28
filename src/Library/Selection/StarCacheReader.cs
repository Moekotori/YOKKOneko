using System.Buffers;
using System.Text;
using System.Text.Json;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Read JSONL in bounded UTF-8 blocks. A cancelled navigation resumes at the
// first unfinished record instead of deserializing the whole prefix again.
internal sealed class StarCacheReader
{
    private const int MaxLine = 1024, BlockSize = 65536;
    private long offset, previousLength;
    private DateTime modified;

    public bool Read(string path, Dictionary<string, SongRating> entries, int limit, CancellationToken token)
    {
        if (!File.Exists(path))
        {
            entries.Clear();
            return true;
        }
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
        long length = file.Length;
        var stamp = File.GetLastWriteTimeUtc(path);
        if (length != previousLength || stamp != modified)
        {
            offset = 0;
            entries.Clear();
            previousLength = length;
            modified = stamp;
        }
        if (length > 48 * 1024 * 1024) return false;
        file.Position = offset;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BlockSize);
        try
        {
            int held = 0;
            bool skipping = false;
            while (file.Position < length && entries.Count < limit)
            {
                token.ThrowIfCancellationRequested();
                int take = (int)Math.Min(length - file.Position, BlockSize - held);
                file.ReadExactly(buffer.AsSpan(held, take));
                var data = buffer.AsSpan(0, held + take);
                while (!data.IsEmpty && entries.Count < limit)
                {
                    token.ThrowIfCancellationRequested();
                    int end = data.IndexOfAny((byte)'\r', (byte)'\n');
                    if (end < 0 && file.Position < length)
                    {
                        skipping |= data.Length > MaxLine * 3;
                        if (skipping) data = [];
                        break;
                    }
                    var line = end < 0 ? data : data[..end];
                    if (offset == 0 && line.StartsWith(Encoding.UTF8.Preamble)) line = line[3..];
                    if (!skipping && !line.IsEmpty && line.Length <= MaxLine * 3 &&
                        (line.Length <= MaxLine || Encoding.UTF8.GetCharCount(line) <= MaxLine))
                        Parse(line, entries);
                    skipping = false;
                    data = end < 0 ? [] : data[(end + 1)..];
                    offset = file.Position - data.Length;
                }
                held = data.Length;
                data.CopyTo(buffer);
            }
            return true;
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }

    private static void Parse(ReadOnlySpan<byte> line, Dictionary<string, SongRating> entries)
    {
        try
        {
            // Older Sunny entries can contain a retired Neko fallback.
            if (JsonSerializer.Deserialize<StarCache.Entry>(line) is { Key.Length: > 0, Value.EndMs: >= 0,
                Value.Difficulty.Stars: >= 0 and < double.PositiveInfinity } row &&
                (!row.Value.HasSv || row.SvRevision == StarCache.SvRevision) &&
                ChartDifficulty.Select(row.Value.Difficulty.Algorithm) == row.Value.Difficulty.Algorithm)
                entries[row.Key] = row.Value;
        }
        catch (JsonException) { /* Ignore interrupted writes. */ }
    }
}
