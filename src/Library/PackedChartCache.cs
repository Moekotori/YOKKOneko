using System.IO.Compression;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

// The library always stores the original package path. Cached streams live only
// for this process. Eviction releases the owner, never an active playback reader.
internal static class PackedChartCache
{
    private readonly record struct Key(string Path, long Size, long Modified, long Revision, string? Inner);
    private sealed record Slot(Key Key, FileStream Owner);
    private static readonly LinkedList<Slot> Recent = [];
    private static readonly SemaphoreSlim Writer = new(1);
    private static long retained;
    private static readonly HashSet<string> Protected = new(Selection.LibrarySources.Paths);

    internal static bool IsProtected(string path)
    {
        lock (Recent) return Protected.Contains(path);
    }

    private static FileStream Temporary() => new(
        Path.Combine(Path.GetTempPath(), $"yokko-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew,
        FileAccess.ReadWrite, FileShare.Read | FileShare.Delete, 65536, FileOptions.DeleteOnClose);

    private static FileStream? Lease(Key key)
    {
        lock (Recent)
        {
            for (var node = Recent.First; node != null; node = node.Next)
            {
                if (node.Value.Key != key) continue;
                Recent.Remove(node);
                Recent.AddFirst(node);
                return new FileStream(node.Value.Owner.Name, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
            }
            return null;
        }
    }

    public static ZipArchive Open(string path, ZipArchiveEntry? inner, CancellationToken token)
    {
        var info = new FileInfo(path);
        var volumes = ArchiveVolumes.Resolve(path);
        var key = new Key(path, info.Length, info.LastWriteTimeUtc.Ticks, volumes.Revision, inner?.FullName);
        string? password = null;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var lease = Lease(key);
            if (lease == null)
            {
                try
                {
                    Writer.Wait(token);
                    try { lease = Lease(key) ?? Build(key, volumes, inner, password, token); }
                    finally { Writer.Release(); }
                }
                catch (InvalidDataException ex) when (ex.Message == "issue.archive.encrypted")
                {
                    // No cache lock, temporary output or volume streams held while awaiting the user.
                    string name = inner == null ? info.Name : $"{info.Name} / {inner.Name}";
                    password = ArchivePasswordScope.Ask(name, password != null, token);
                    continue;
                }
            }
            try { return new ZipArchive(lease, ZipArchiveMode.Read); }
            catch { lease.Dispose(); throw; }
        }
    }

    private static FileStream Build(Key key, ArchiveVolumes volumes, ZipArchiveEntry? inner, string? password,
        CancellationToken token)
    {
        var owner = Temporary();
        try
        {
            var inputs = new List<Stream>();
            try
            {
                if (inner != null) inputs.Add(CopyInner(inner, token));
                else foreach (string path in volumes.Paths)
                {
                    token.ThrowIfCancellationRequested();
                    inputs.Add(File.OpenRead(path));
                }
                PackedCharts.ConvertToZip(inputs, inner?.FullName ?? volumes.Name, owner, password, token);
            }
            finally { foreach (var input in inputs) input.Dispose(); }
            owner.Flush();
            token.ThrowIfCancellationRequested();
            lock (Recent)
            {
                if (password != null) Protected.Add(key.Path);
                Recent.AddFirst(new Slot(key, owner));
                retained += owner.Length;
                while (Recent.Count > 1 && (Recent.Count > 48 || retained > 8L << 30))
                {
                    var oldest = Recent.Last!.Value.Owner;
                    Recent.RemoveLast();
                    retained -= oldest.Length;
                    oldest.Dispose();
                }
            }
        }
        catch { owner.Dispose(); throw; }
        return Lease(key)!;
    }

    public static FileStream CopyInner(ZipArchiveEntry entry, CancellationToken token)
    {
        if (entry.Length is <= 0 or > 2L << 30) throw new InvalidDataException("issue.archive.pack_size");
        var output = Temporary();
        try
        {
            using var input = entry.Open();
            Span<byte> buffer = stackalloc byte[32768];
            long left = entry.Length;
            while (left > 0)
            {
                token.ThrowIfCancellationRequested();
                int count = (int)Math.Min(left, buffer.Length);
                input.ReadExactly(buffer[..count]);
                output.Write(buffer[..count]);
                left -= count;
            }
            if (input.ReadByte() != -1) throw new InvalidDataException("issue.archive.nested_length");
            output.Position = 0;
            return output;
        }
        catch { output.Dispose(); throw; }
    }
}
