namespace YokkoNeko.Windows.Audio.Decoding;

// The music decoder needs the first MPEG frame, not any embedded pictures.
internal static class Id3Header
{
    internal static long AudioStart(Stream file)
    {
        Span<byte> header = stackalloc byte[10];
        if (file.Length < header.Length) return 0;
        file.ReadExactly(header);
        if (!header[..3].SequenceEqual("ID3"u8)) return 0;
        if (header[3] is < 2 or > 4 || header[4] == 0xff)
            throw new InvalidDataException("issue.audio.id3");

        // All ID3v2 tag sizes use four seven-bit bytes, excluding the header
        // and (in v2.4 only) an optional ten-byte footer.
        int size = 0;
        foreach (byte part in header[6..])
        {
            if (part >= 128) throw new InvalidDataException("issue.audio.id3_size");
            size = (size << 7) | part;
        }
        int start = header.Length + size;
        if (header[3] == 4 && (header[5] & 0x10) != 0) start += 10;
        if (start > file.Length) throw new InvalidDataException("issue.audio.id3_short");
        return start;
    }
}
