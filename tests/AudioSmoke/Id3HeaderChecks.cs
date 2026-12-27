using YokkoNeko.Windows.Audio.Decoding;

internal static class Id3HeaderChecks
{
    public static void Run()
    {
        // The tag body is deliberately unreadable. Only the ten-byte header is needed.
        Check(new byte[10], 0);
        Check([0xff, 0xfb], 0);
        Check([73, 68, 51, 2, 0, 0, 0, 0, 0, 0], 0);
        Check([73, 68, 51, 3, 0, 0x80, 0, 64, 1, 9], 1_048_713);
        Check([73, 68, 51, 4, 0, 0x10, 0, 0, 0, 7], 17);
        Reject([73, 68, 51, 3, 0, 0, 0, 0x80, 0, 1]);
        Reject([73, 68, 51, 4, 0, 0, 0, 0, 0, 1]);
        Console.WriteLine("ID3v2 audio offsets, header-only reads and invalid sizes passed");
    }

    private static void Check(byte[] header, int body)
    {
        using var file = new HeaderOnly(header, body);
        long expected = header.AsSpan().StartsWith("ID3"u8) ? header.Length + body : 0;
        if (Id3Header.AudioStart(file) != expected) throw new Exception("Wrong first MPEG frame");
    }

    private static void Reject(byte[] header)
    {
        try { Check(header, 0); }
        catch (InvalidDataException) { return; }
        throw new Exception("Invalid tag accepted");
    }

    private sealed class HeaderOnly(byte[] header, int body) : MemoryStream(header)
    {
        public override long Length => base.Length + body;
    }
}
