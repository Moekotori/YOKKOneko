using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using YokkoNeko.Updates;

namespace YokkoNeko.Release;

// Content-defined cuts let unchanged data after an insertion keep its block hashes.
public sealed class BlockWriter(Stream output)
{
    private const int Min = 64 * 1024, Max = 1024 * 1024;
    private readonly byte[] raw = new byte[Max];
    private readonly byte[] encoded = new byte[2 * Max];

    public GameFile Pack(string name, Stream input)
    {
        var blocks = new List<Block>();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int remaining = 0;
        while (true)
        {
            int count = remaining + input.ReadAtLeast(raw.AsSpan(remaining), Max - remaining, false);
            if (count == 0) break;
            int size = Cut(raw.AsSpan(0, count));
            var chunk = raw.AsSpan(0, size);
            hash.AppendData(chunk);
            if (!BrotliEncoder.TryCompress(chunk, encoded, out int packed, quality: 4, window: 20))
                throw new InvalidDataException($"Brotli failed for {name}, {size} bytes.");
            blocks.Add(new(ReleaseManifest.Hash(chunk), size, output.Position, packed));
            output.Write(encoded, 0, packed);
            remaining = count - size;
            raw.AsSpan(size, remaining).CopyTo(raw);
        }
        return new(name, Convert.ToHexString(hash.GetHashAndReset()), blocks.ToArray());
    }

    private static int Cut(ReadOnlySpan<byte> bytes)
    {
        uint gear = 0;
        for (int i = Min - 32; i < bytes.Length; i++)
        {
            uint word = unchecked((bytes[i] + 1u) * 0x9e3779b9u);
            gear = unchecked((gear << 1) + BitOperations.RotateLeft(word, bytes[i] & 31));
            if (i + 1 >= Min && (gear & 0x3ffff) == 0) return i + 1;
        }
        return bytes.Length;
    }
}
