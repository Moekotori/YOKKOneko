using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Replays;

internal sealed record ArchivedReplay(string Digest, string Name, string Origin, long Size, long Modified,
    long Stored, ReplayHeader Header, bool Local)
{
    [JsonIgnore] public string FileName => Digest + (Header.Source switch
    {
        ReplaySource.Osu => ".osr", ReplaySource.Quaver => ".qr", ReplaySource.Malody => ".mr",
        ReplaySource.Etterna => ".ettr", ReplaySource.Beatoraja => ".brd", ReplaySource.Yokko => ".ykr",
        ReplaySource.Neko => ".ynr", _ => throw new InvalidDataException("issue.replay.format")
    });

    [JsonIgnore] public long Played => Header.PlayedAt is > 0 and <= 253402300799 ? Header.PlayedAt :
        new DateTimeOffset(Modified, TimeSpan.Zero).ToUnixTimeSeconds();
}

// Imported files are immutable copies. Local YNRs remain in the score store.
// The manifest is a disposable cache; a cancelled import can be recovered from
// complete, content-addressed files even if its last manifest write never ran.
internal sealed class ReplayArchive
{
    private const long ByteLimit = 1024L * 1024 * 1024;
    private readonly string copies, local, manifest;
    private readonly Dictionary<string, ArchivedReplay> items = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ArchivedReplay> known = new(LibrarySources.Paths);
    private long bytes;
    private bool dirty;
    public int Count => items.Count;
    public IEnumerable<ArchivedReplay> Items => items.Values;
    public string LocalDirectory => local;

    public ReplayArchive(string directory, CancellationToken token)
    {
        // Godot supplies forward slashes even on Windows. Match FileInfo.DirectoryName.
        directory = Path.GetFullPath(directory);
        copies = Path.Combine(directory, "imported-replays");
        local = Path.Combine(directory, "replays");
        manifest = Path.Combine(copies, "index-v1.jsonl");
        if (!Directory.Exists(copies)) return;
        if (new FileInfo(manifest) is { Exists: true, Length: <= 64 * 1024 * 1024 })
        {
            foreach (string line in File.ReadLines(manifest))
            {
                token.ThrowIfCancellationRequested();
                if (items.Count == ReplayLocations.Limit) break;
                try
                {
                    if (line.Length > 32768 || JsonSerializer.Deserialize<ArchivedReplay>(line) is not
                        { Digest.Length: 64, Name.Length: > 0 and <= 512, Origin.Length: > 0,
                            Size: > 0 and <= ReplayReader.MaxBytes, Modified: >= 0,
                            Header: { ChartKey.Length: > 0 and <= 80, Player.Length: <= 160, Mods: not null, Rules: not null } } item ||
                        !item.Digest.All(char.IsAsciiHexDigit) || !Enum.IsDefined(item.Header.Source) ||
                        item.Modified > DateTime.MaxValue.Ticks || item.Local && !LocalName(item.Name)) continue;
                    if (!Intact(item)) { dirty = true; continue; }
                    if (item.Header is { Source: ReplaySource.Osu or ReplaySource.Quaver, Summary: { Accuracy: null } summary })
                    {
                        using var input = File.OpenRead(Location(item));
                        double accuracy = ReplayReader.ReadArchivedAccuracy(input, item.Header);
                        item = item with { Header = item.Header with { Summary = summary with { Accuracy = accuracy } } };
                        dirty = true;
                    }
                    Remember(item);
                }
                catch (Exception e) when (e is JsonException or FormatException || ScanBuilder.FileError(e)) { dirty = true; }
            }
        }
        foreach (string path in Directory.EnumerateFiles(copies, "*", new EnumerationOptions
                 { AttributesToSkip = FileAttributes.Offline | FileAttributes.ReparsePoint }))
        {
            token.ThrowIfCancellationRequested();
            if (items.Count == ReplayLocations.Limit) break;
            string digest = Path.GetFileNameWithoutExtension(path);
            if (digest.Length != 64 || items.ContainsKey(digest) || !ReplayReader.Supports(path)) continue;
            try { Import(new(path, Path.GetFileName(path)), token, recover: digest); }
            catch (Exception e) when (ScanBuilder.FileError(e)) { }
        }
    }

    private static bool LocalName(string name) => name.EndsWith(".ynr", StringComparison.OrdinalIgnoreCase) &&
        Guid.TryParseExact(name.AsSpan(0, name.Length - 4), "N", out _);

    public string Location(ArchivedReplay item) =>
        item.Local ? Path.Combine(local, item.Name) : Path.Combine(copies, item.FileName);

    private void Remember(ArchivedReplay item)
    {
        if (!items.TryAdd(item.Digest, item)) return;
        known[item.Origin] = item;
        if (!item.Local) bytes += item.Size;
    }

    private bool Intact(ArchivedReplay item)
    {
        var file = new FileInfo(Location(item));
        return file.Exists && file.Length == item.Size && file.LastWriteTimeUtc.Ticks == item.Stored;
    }

    private void Forget(ArchivedReplay item)
    {
        items.Remove(item.Digest);
        if (known.GetValueOrDefault(item.Origin) == item) known.Remove(item.Origin);
        if (!item.Local) bytes -= item.Size;
        dirty = true;
    }

    public void Recheck(CancellationToken token)
    {
        // A local score may have been removed or a saved copy changed while the picker was parked.
        foreach (var item in items.Values)
        {
            token.ThrowIfCancellationRequested();
            if (!Intact(item)) Forget(item);
        }
    }

    public (ArchivedReplay Entry, bool Added) Import(ReplayCandidate candidate, CancellationToken token,
        bool automatic = false, string? recover = null)
    {
        token.ThrowIfCancellationRequested();
        var file = new FileInfo(candidate.Path);
        if (!file.Exists || file.Length is <= 0 or > ReplayReader.MaxBytes)
            throw new InvalidDataException("issue.replay.size");
        long stamp = file.LastWriteTimeUtc.Ticks;
        bool own = LibrarySources.Paths.Equals(file.DirectoryName, local) && LocalName(file.Name);
        if (automatic && known.TryGetValue(file.FullName, out var cached) &&
            cached.Local == own && cached.Modified == stamp && cached.Size == file.Length)
            return (cached, false);
        byte[] data;
        using (var input = file.OpenRead()) data = ReplayReader.ReadContent(input, candidate.Name);
        string digest = Convert.ToHexString(SHA256.HashData(data));
        if (recover != null && !digest.Equals(recover, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("issue.replay.changed");
        bool exists = items.TryGetValue(digest, out var previous);
        // Re-link a local trace previously cached as an import, even after manifest recovery.
        if (previous != null && (!own || previous.Local) && Intact(previous)) return (previous, false);

        using var source = new MemoryStream(data, writable: false);
        var header = ReplayReader.Decode(source, candidate.Name, token).Header;
        if (header.Summary is { } summary && candidate.Title != null)
            header = header with { Summary = (summary with
                { Title = candidate.Title, Difficulty = candidate.Difficulty }).Bounded() };
        if (!exists && (items.Count >= ReplayLocations.Limit || !own && bytes + data.Length > ByteLimit))
            throw new InvalidDataException("issue.replay.full");
        var entry = new ArchivedReplay(digest, Path.GetFileName(candidate.Name), file.FullName,
            data.Length, stamp, stamp, header, own);
        string path = Location(entry);
        token.ThrowIfCancellationRequested();
        if (!own && recover == null)
        {
            Directory.CreateDirectory(copies);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, data);
                token.ThrowIfCancellationRequested();
                File.Move(temporary, path, true);
            }
            finally { File.Delete(temporary); }
            entry = entry with { Stored = File.GetLastWriteTimeUtc(path).Ticks };
        }
        if (previous != null) Forget(previous);
        Remember(entry);
        dirty = true;
        return (entry, !exists);
    }

    public void Save(CancellationToken token)
    {
        if (!dirty) return;
        Directory.CreateDirectory(copies);
        string temporary = manifest + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new StreamWriter(temporary))
                foreach (var entry in items.Values)
                {
                    token.ThrowIfCancellationRequested();
                    writer.WriteLine(JsonSerializer.Serialize(entry));
                }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, manifest, true);
            dirty = false;
        }
        finally { File.Delete(temporary); }
    }
}
