using System.Runtime.InteropServices;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

// Versioned, local NoMod classifications. The lookup table exists only while
// restoring a snapshot. Subsequent queries use the per-difficulty mask.
internal sealed class PatternArchive(string directory)
{
    private const int Limit = 125_000;
    private readonly string path = Path.Combine(directory, $"patterns-v1-msd515-thumb{LocalScore.SharedThumbRevision}.bin");
    private readonly object gate = new();
    private WeakReference<PatternTags>? restored;

    private readonly record struct Key(Guid First, Guid Second, int Difficulty, int Format);
    private readonly record struct Entry(Key Chart, int Label);

    private static bool Identify(IndexedChart chart, bool autoScratch, out Key key)
    {
        key = default;
        var digest = (chart.OsuMd5 ?? chart.Sha256).AsSpan();
        Guid second = default;
        if (digest.Length is not (32 or 64) || !Guid.TryParseExact(digest[..32], "N", out var first) ||
            digest.Length == 64 && !Guid.TryParseExact(digest[32..], "N", out second)) return false;
        var m = chart.Metadata;
        int format = (int)m.Format | (digest.Length << 8) | (m.Bms(autoScratch).Automatic ? 1 << 16 : 0);
        key = new(first, second, m.DifficultyIndex, format);
        return true;
    }

    public void Restore(IndexedChart[] charts, PatternTags tags, bool autoScratch, CancellationToken token)
    {
        lock (gate)
        {
            if (restored != null && restored.TryGetTarget(out var previous) && previous == tags) return;
            try
            {
                if (File.Exists(path))
                {
                    using var file = File.OpenRead(path);
                    Span<Entry> block = stackalloc Entry[128];
                    int size = MemoryMarshal.AsBytes(block[..1]).Length;
                    if (file.Length % size != 0 || file.Length / size > Limit) return;
                    var saved = new Dictionary<Key, byte>((int)(file.Length / size));
                    while (file.Position < file.Length)
                    {
                        token.ThrowIfCancellationRequested();
                        var chunk = block[..(int)Math.Min(block.Length, (file.Length - file.Position) / size)];
                        file.ReadExactly(MemoryMarshal.AsBytes(chunk));
                        foreach (var entry in chunk)
                            if (entry.Label is > 0 and < 128) saved[entry.Chart] = (byte)entry.Label;
                    }
                    for (int id = 0; id < charts.Length; id++)
                    {
                        if ((id & 255) == 0) token.ThrowIfCancellationRequested();
                        if (tags.Pending(id) && Identify(charts[id], autoScratch, out var key) &&
                            saved.TryGetValue(key, out byte label)) tags.Restore(id, label);
                    }
                }
                restored = new(tags);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    public void Save(IndexedChart[] charts, PatternTags tags, bool autoScratch, CancellationToken token)
    {
        lock (gate)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(directory);
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536))
                {
                    Span<Entry> entry = stackalloc Entry[1];
                    int count = 0;
                    for (int id = 0; id < charts.Length && count < Limit; id++)
                    {
                        if ((id & 255) == 0) token.ThrowIfCancellationRequested();
                        byte label = tags.Export(id);
                        if (label == 0 || !Identify(charts[id], autoScratch, out var key)) continue;
                        entry[0] = new(key, label);
                        file.Write(MemoryMarshal.AsBytes(entry));
                        count++;
                    }
                    if (count == 0) return;
                }
                token.ThrowIfCancellationRequested();
                File.Move(temp, path, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            finally
            {
                try { File.Delete(temp); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
