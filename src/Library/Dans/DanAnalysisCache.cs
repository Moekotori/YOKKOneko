using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Dans;

// One bounded, replaceable snapshot. Null means an ordinary chart, a missing key needs analysis.
internal sealed class DanAnalysisCache
{
    private const int Version = 1;
    private const int MaxBytes = 12 * 1024 * 1024;
    private sealed record Snapshot(int Version, Guid Library, Dictionary<Guid, DanAnalysis?> Items);
    private readonly string path;
    private readonly Guid[] keys;
    private readonly Snapshot current;
    private bool dirty;

    public DanAnalysisCache(string directory, IndexedChart[] charts, CancellationToken token)
    {
        path = Path.Combine(directory, "dan-analysis.cache");
        keys = Fingerprints(charts, token);
        var library = new Guid(SHA256.HashData(MemoryMarshal.AsBytes(keys.AsSpan())).AsSpan(0, 16));
        var previous = Load();
        if (previous?.Library == library)
        {
            current = previous;
            return;
        }
        dirty = true;
        current = new(Version, library, new(keys.Length));
        if (previous == null) return;
        // A newly imported single may supply a previously unknown song title.
        foreach (var key in keys)
            if (previous.Items.TryGetValue(key, out var item) && item?.SearchedLibrary != true)
                current.Items[key] = item;
    }

    public bool TryRead(int index, out DanAnalysis? result) => current.Items.TryGetValue(keys[index], out result);

    public void Remember(int index, DanAnalysis? result)
    {
        current.Items[keys[index]] = result;
        dirty = true;
    }

    // Include mounted overrides and path-based recognition, but ignore play times and scores.
    private static Guid[] Fingerprints(IndexedChart[] charts, CancellationToken token)
    {
        var keys = new Guid[charts.Length];
        using var bytes = new MemoryStream(1024);
        using var writer = new BinaryWriter(bytes);
        Span<byte> digest = stackalloc byte[32];
        for (int i = 0; i < charts.Length; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            var chart = charts[i];
            var m = chart.Metadata;
            bytes.Position = 0;
            writer.Write(chart.OsuMd5 ?? "");
            writer.Write(chart.Sha256 ?? "");
            writer.Write(m.DifficultyIndex);
            writer.Write((int)chart.Source);
            writer.Write(chart.File.Path);
            writer.Write(chart.File.Container ?? "");
            writer.Write(chart.File.Entry ?? "");
            writer.Write((int)m.Format);
            writer.Write(m.Keys ?? -1);
            writer.Write(m.HasScratch);
            writer.Write(m.NoteCount ?? -1);
            writer.Write(m.HoldCount ?? -1);
            writer.Write(SongIndex.LengthMs(m));
            writer.Write(m.BeatmapSetId ?? -1);
            writer.Write(m.BeatmapId ?? -1);
            writer.Write(m.Title);
            writer.Write(m.TitleUnicode ?? "");
            writer.Write(m.Artist);
            writer.Write(m.Creator);
            writer.Write(m.Difficulty);
            writer.Write(m.AudioName ?? "");
            writer.Write(m.Osu?.Source ?? "");
            writer.Write(m.Osu?.Tags ?? "");
            SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Position), digest);
            keys[i] = new Guid(digest[..16]);
        }
        return keys;
    }

    private Snapshot? Load()
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length is <= 32 or > MaxBytes) return null;
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            var payload = bytes.AsSpan(32);
            if (!SHA256.HashData(payload).AsSpan().SequenceEqual(bytes.AsSpan(0, 32))) return null;
            var snapshot = JsonSerializer.Deserialize<Snapshot>(payload);
            return snapshot is { Version: Version, Items: not null } ? snapshot : null;
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is JsonException) { return null; }
    }

    public void Save(CancellationToken token)
    {
        if (!dirty) return;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(current);
            if (payload.Length + 32 > MaxBytes) return;
            token.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var file = File.Create(temp))
            {
                file.Write(SHA256.HashData(payload));
                file.Write(payload);
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, path, true);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is JsonException) { }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
    }
}
