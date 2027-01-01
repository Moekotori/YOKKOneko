using System.Buffers;
using System.Text;

namespace YokkoNeko.Library.Index;

// A small, file-local string table shares titles, tags and asset paths between
// difficulties. Never intern player data in the process-wide string pool.
internal sealed class IndexOutput(Stream stream) : BinaryWriter(stream, Utf8, leaveOpen: true)
{
    internal static readonly UTF8Encoding Utf8 = new(false, true);
    internal const int MaxStrings = 262_144, MaxField = 1 << 20;
    private readonly Dictionary<string, int> strings = new(StringComparer.Ordinal);
    public long BytesWritten => OutStream.Position;

    public void Text(string? value)
    {
        if (value == null) { Write((byte)0); return; }
        if (strings.TryGetValue(value, out int id)) { Write7BitEncodedInt(id); return; }
        if (Utf8.GetByteCount(value) > MaxField) throw new InvalidDataException("issue.library.index");
        if (strings.Count < MaxStrings) strings.Add(value, strings.Count + 2);
        Write((byte)1);
        Write(value);
    }

    public void Integer(int? value)
    {
        Write(value.HasValue);
        if (value.HasValue) Write(value.Value);
    }

    public void Number(double? value)
    {
        Write(value.HasValue);
        if (value.HasValue) Write(value.Value);
    }

    public void FileRef(LibraryFile? file)
    {
        Text(file?.Path);
        if (file == null) return;
        Text(file.Entry);
        Text(file.Container);
    }
}

internal sealed class IndexInput(Stream stream) : BinaryReader(stream, IndexOutput.Utf8, leaveOpen: true)
{
    // Keep growing string tables off the large object heap. No copies of previous pages.
    private const int PageBits = 12, PageSize = 1 << PageBits;
    private readonly List<string[]> pages = [];
    private int count;

    public int Count(int maximum)
    {
        int count = ReadInt32();
        if (count < 0 || count > maximum) throw new InvalidDataException("issue.library.index");
        return count;
    }

    public string? Text()
    {
        int code = Read7BitEncodedInt();
        if (code == 0) return null;
        if (code != 1)
        {
            int id = code - 2;
            if ((uint)id >= count) throw new InvalidDataException("issue.library.index");
            return pages[id >> PageBits][id & (PageSize - 1)];
        }
        int size = Read7BitEncodedInt();
        if ((uint)size > IndexOutput.MaxField) throw new InvalidDataException("issue.library.index");
        byte[]? rented = null;
        Span<byte> data = size <= 256 ? stackalloc byte[size] : (rented = ArrayPool<byte>.Shared.Rent(size)).AsSpan(0, size);
        try
        {
            BaseStream.ReadExactly(data);
            string value = IndexOutput.Utf8.GetString(data);
            if (count < IndexOutput.MaxStrings)
            {
                int slot = count & (PageSize - 1);
                if (slot == 0) pages.Add(new string[PageSize]);
                pages[^1][slot] = value;
                count++;
            }
            return value;
        }
        finally { if (rented != null) ArrayPool<byte>.Shared.Return(rented); }
    }

    public string Required() => Text() ?? throw new InvalidDataException("issue.library.index");
    public int? Integer() => ReadBoolean() ? ReadInt32() : null;
    public double? Number() => ReadBoolean() ? ReadDouble() : null;

    public LibraryFile? FileRef(LibraryFile? previous = null)
    {
        if (Text() is not { } path) return null;
        if (!Path.IsPathFullyQualified(path) || path.Contains('\0')) throw new InvalidDataException("issue.library.index");
        string? entry = Text(), container = Text();
        if (previous != null && previous.Path == path && previous.Entry == entry && previous.Container == container)
            return previous;
        return new(path, entry) { Container = container };
    }
}
