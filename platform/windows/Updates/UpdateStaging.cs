using static YokkoNeko.Updates.ReleaseManifest;

namespace YokkoNeko.Updates;

public sealed class UpdateStaging(InstallPaths paths, ReleaseSource source)
{
    private sealed record Location(string Path, long Offset);

    public async Task Prepare(AvailableUpdate update, Action<long, long> progress, CancellationToken token)
    {
        using var exclusive = paths.Lock();
        if (File.Exists(paths.Work("pending"))) throw new IOException("Recover the interrupted update first.");
        string resume = paths.Work("resume");
        if (!File.Exists(resume) || File.ReadAllText(resume) != update.Target.PackSha256)
        {
            paths.ClearWork("stage", "cache");
            File.WriteAllText(resume, update.Target.PackSha256);
        }
        string ready = paths.Staged(Name);
        InstallPaths.EnsureParent(ready);
        File.Delete(ready);
        var local = new Dictionary<string, Location>();
        foreach (var file in update.Current.Files)
        {
            long offset = 0;
            string path = paths.Live(file.Path);
            foreach (var block in file.Blocks)
            {
                local.TryAdd(block.Sha256, new(path, offset));
                offset += block.Size;
            }
        }

        long done = 0, total = update.DownloadBytes;
        foreach (var file in update.Target.Files)
        {
            token.ThrowIfCancellationRequested();
            string staged = paths.Staged(file.Path);
            if (Matches(paths.Live(file.Path), file.Sha256) || Matches(staged, file.Sha256))
            {
                done += file.Blocks.Where(b => !local.ContainsKey(b.Sha256)).Sum(b => (long)b.Packed);
                continue;
            }
            InstallPaths.EnsureParent(staged);
            using (var output = File.Create(staged))
            {
                foreach (var block in file.Blocks)
                {
                    token.ThrowIfCancellationRequested();
                    bool known = local.TryGetValue(block.Sha256, out var location);
                    byte[]? bytes = known ? Reuse(location!, block) : null;
                    if (bytes == null)
                    {
                        if (known) total += block.Packed;
                        var part = paths.Work($"cache/{block.Offset}.part");
                        InstallPaths.EnsureParent(part);
                        bytes = await source.Read(update.Target.Version, block, part, token);
                        done += block.Packed;
                        progress(done, total);
                    }
                    output.Write(bytes);
                }
            }
            if (!Matches(staged, file.Sha256)) throw new InvalidDataException("Staged file mismatch.");
        }
        token.ThrowIfCancellationRequested();
        File.WriteAllBytes(ready, update.Signed);
        progress(total, total);
    }

    private static byte[]? Reuse(Location location, Block block)
    {
        if (!File.Exists(location.Path)) return null;
        using var input = File.OpenRead(location.Path);
        if (input.Length < location.Offset + block.Size) return null;
        input.Position = location.Offset;
        var bytes = new byte[block.Size];
        input.ReadExactly(bytes);
        return Hash(bytes) == block.Sha256 ? bytes : null;
    }
}
