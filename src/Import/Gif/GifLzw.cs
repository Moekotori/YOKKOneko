namespace YokkoNeko.Import;

// GIF89a packs variable-width codes least-significant bit first. A dictionary
// belongs to one image descriptor, not to each individual data sub-block.
internal sealed class GifLzw
{
    private readonly ushort[] prefix = new ushort[4096];
    private readonly byte[] suffix = new byte[4096];
    private readonly byte[] stack = new byte[4097];

    public void Decode(ref ReadOnlySpan<byte> source, Span<byte> pixels, CancellationToken token)
    {
        if (source.IsEmpty || source[0] is < 2 or > 8) throw Invalid();
        int size = source[0], clear = 1 << size, stop = clear + 1;
        int width = size + 1, next = stop + 1, previous = -1;
        int at = 1, left = 0, bits = 0, buffer = 0, written = 0;
        byte first = 0;
        while (written < pixels.Length)
        {
            while (bits < width)
            {
                if (left == 0)
                {
                    if (at >= source.Length || (left = source[at++]) == 0 || at + left > source.Length)
                        throw Invalid();
                    if ((at & 0x3fff) < 256) token.ThrowIfCancellationRequested();
                }
                buffer |= source[at++] << bits;
                bits += 8;
                left--;
            }
            int code = buffer & ((1 << width) - 1);
            buffer >>= width;
            bits -= width;
            if (code == clear)
            {
                width = size + 1;
                next = stop + 1;
                previous = -1;
                continue;
            }
            if (code == stop || code > next || previous < 0 && code >= clear) throw Invalid();
            int count = 0, p = code;
            if (code == next)
            {
                stack[count++] = first;
                p = previous;
            }
            while (p >= clear)
            {
                if (p <= stop || p >= next || count >= 4096) throw Invalid();
                stack[count++] = suffix[p];
                p = prefix[p];
            }
            first = (byte)p;
            stack[count++] = first;
            if (count > pixels.Length - written) throw Invalid();
            while (count > 0) pixels[written++] = stack[--count];
            if (previous >= 0 && next < 4096)
            {
                prefix[next] = (ushort)previous;
                suffix[next++] = first;
                if (next == 1 << width && width < 12) width++;
            }
            previous = code;
        }
        // Discard the end code and padding, stopping at the zero-sized block.
        at += left;
        while (at < source.Length && source[at] != 0) at += 1 + source[at];
        if (at >= source.Length) throw Invalid();
        source = source[(at + 1)..];
    }

    private static InvalidDataException Invalid() => new("issue.image.format");
}
