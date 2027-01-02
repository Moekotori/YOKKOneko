using static System.Buffers.Binary.BinaryPrimitives;

namespace YokkoNeko.Import;

// Sequential reader for unprotected sample data. The stream can be a non-seekable
// ZIP member. Consume unused slots without materializing their payloads.
public sealed class OjmBank
{
    private readonly Stream input;
    private readonly long size;
    private readonly CancellationToken token;
    private long position;
    private readonly byte[] scratch = new byte[16384];

    public OjmBank(Stream input, long size, CancellationToken token)
    {
        if (size is < 20 or > (256L << 20)) throw Invalid();
        this.input = input;
        this.size = size;
        this.token = token;
    }

    internal static string Name(int slot, bool music) => (music ? "M" : "W") + slot.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static InvalidDataException Invalid() => new("issue.audio.ojm");

    public void Read(Func<string, bool> wanted, Func<string, string, Stream> create)
    {
        Span<byte> header = stackalloc byte[56];
        ReadBytes(header[..20]);
        if (header[..4].SequenceEqual("M30\0"u8))
        {
            if (ReadInt32LittleEndian(header[8..]) != 0) throw Invalid();
            int count = ReadInt32LittleEndian(header[12..]), start = ReadInt32LittleEndian(header[16..]);
            if (count is < 0 or > 131072 || start < 28) throw Invalid();
            SkipTo(start);
            for (int i = 0; i < count; i++)
            {
                ReadBytes(header[..52]);
                int codec = ReadUInt16LittleEndian(header[36..]);
                if (codec is not (0 or 5)) throw Invalid();
                Sample(Name(ReadUInt16LittleEndian(header[44..]), codec == 0), ReadInt32LittleEndian(header[32..]), default);
            }
            return;
        }

        bool omc = header[..4].SequenceEqual("OMC\0"u8);
        if (!omc && !header[..4].SequenceEqual("OJM\0"u8)) throw Invalid();
        int wave = ReadInt32LittleEndian(header[8..]), ogg = ReadInt32LittleEndian(header[12..]);
        if (wave < 20 || ogg < wave || ogg > size) throw Invalid();
        SkipTo(wave);
        for (int i = 0; position < ogg; i++)
        {
            if (i >= 65536 || ogg - position < 56) throw Invalid();
            ReadBytes(header);
            int length = ReadInt32LittleEndian(header[52..]);
            string key = Name(i, false);
            if (length > ogg - position || omc && length > 0 && wanted(key)) throw Invalid();
            Sample(key, length, header.Slice(32, 16));
        }
        for (int i = 0; position < size; i++)
        {
            if (i >= 65536) throw Invalid();
            ReadBytes(header[..36]);
            Sample(Name(i, true), ReadInt32LittleEndian(header[32..]), default);
        }

        void Sample(string key, int length, ReadOnlySpan<byte> format)
        {
            if (length < 0 || length > size - position) throw Invalid();
            if (length == 0 || !wanted(key))
            {
                SkipTo(position + length);
                return;
            }
            using var output = create(key, format.IsEmpty ? ".ogg" : ".wav");
            if (format.IsEmpty)
            {
                if (length < 4) throw Invalid();
                ReadBytes(scratch.AsSpan(0, 4));
                if (!scratch.AsSpan(0, 4).SequenceEqual("OggS"u8)) throw Invalid();
                output.Write(scratch, 0, 4);
                length -= 4;
            }
            else
            {
                if (ReadUInt16LittleEndian(format) != 1) throw Invalid();
                "RIFF"u8.CopyTo(scratch);
                WriteInt32LittleEndian(scratch.AsSpan(4), 36 + length);
                "WAVEfmt "u8.CopyTo(scratch.AsSpan(8));
                WriteInt32LittleEndian(scratch.AsSpan(16), 16);
                format.CopyTo(scratch.AsSpan(20));
                "data"u8.CopyTo(scratch.AsSpan(36));
                WriteInt32LittleEndian(scratch.AsSpan(40), length);
                output.Write(scratch, 0, 44);
            }
            while (length > 0)
            {
                int chunk = Math.Min(length, scratch.Length);
                ReadBytes(scratch.AsSpan(0, chunk));
                output.Write(scratch, 0, chunk);
                length -= chunk;
            }
        }
    }

    private void SkipTo(long offset)
    {
        if (offset < position || offset > size) throw Invalid();
        while (position < offset) ReadBytes(scratch.AsSpan(0, (int)Math.Min(scratch.Length, offset - position)));
    }

    private void ReadBytes(Span<byte> bytes)
    {
        if (bytes.Length > size - position) throw Invalid();
        token.ThrowIfCancellationRequested();
        input.ReadExactly(bytes);
        position += bytes.Length;
    }
}
