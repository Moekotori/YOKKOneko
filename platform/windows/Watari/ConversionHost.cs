using System.Text;
using Microsoft.ClearScript.JavaScript;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Windows.Watari;

// V8 gets integer handles, never image arrays in JSON. Unchanged source images
// are encoded once, even where a writer needs a file under several names.
internal sealed class ConversionHost(Action<string, byte[]> write, CancellationToken token,
    Func<int, int, byte[]>? read = null) : IDisposable
{
    private readonly Dictionary<int, byte[]> blobs = new();
    private readonly Dictionary<int, SkinPixels> sheets = new();
    private readonly Dictionary<int, int> loaded = new();
    private readonly SkinPainter painter = new(token);
    private int next;
    private long remaining = 192L << 20;

    internal int AddSheet(SkinPixels pixels)
    {
        sheets.Add(++next, pixels);
        return next;
    }

    internal int Store(byte[] data)
    {
        token.ThrowIfCancellationRequested();
        if ((remaining -= data.Length) < 0 || next >= 12288) throw new InvalidDataException("issue.skin.resource_size");
        blobs.Add(++next, data);
        return next;
    }

    public int Read(int index, int limit)
    {
        if (!loaded.TryGetValue(index, out int id))
            loaded[index] = id = Store(read!(index, limit));
        if (Size(id) > limit) throw new InvalidDataException("issue.skin.resource_size");
        return id;
    }

    public int Size(int id) => blobs[id].Length;
    public int StoreBytes(IArrayBuffer data) => Store(data.GetBytes());
    public void Copy(int id, int offset, IArrayBuffer buffer) =>
        buffer.WriteBytes(blobs[id], (ulong)offset, buffer.Size, 0);
    public void Encode(string value, IArrayBuffer buffer) =>
        buffer.WriteBytes(Encoding.UTF8.GetBytes(value), 0, buffer.Size, 0);
    public string Decode(IArrayBuffer buffer, bool gbk, bool fatal) =>
        (gbk ? Encoding.GetEncoding(936) : new UTF8Encoding(false, fatal)).GetString(buffer.GetBytes()).TrimStart('\ufeff');

    private SkiaSharp.SKBitmap Image(int id) => sheets.TryGetValue(id, out var sheet)
        ? painter.Sheet(id, sheet) : painter.Decode(id, blobs[id]);

    public int Paint(int width, int height, string layers)
    {
        using var bitmap = painter.Draw(width, height, layers, Image);
        return Store(SkinPainter.Png(bitmap));
    }

    public void Pixels(int width, int height, string layers, IArrayBuffer buffer)
    {
        using var bitmap = painter.Draw(width, height, layers, Image);
        var data = SkinPainter.Rgba(bitmap);
        buffer.WriteBytes(data, 0, (ulong)data.Length, 0);
    }

    public void WriteText(string name, string text) => write(name, Encoding.UTF8.GetBytes(text));

    public void Write(string name, int id)
    {
        token.ThrowIfCancellationRequested();
        if (!blobs.TryGetValue(id, out var bytes))
        {
            bytes = SkinPainter.Png(Image(id));
            if ((remaining -= bytes.Length) < 0) throw new InvalidDataException("issue.skin.resource_size");
            blobs[id] = bytes;
        }
        write(name, bytes);
    }

    public void Dispose() => painter.Dispose();
}
