using static YokkoNeko.Updates.ReleaseManifest;

namespace YokkoNeko.Updates;

// Called only by the detached installer, with the old game closed.
public sealed class InstallTransaction(InstallPaths paths, byte[]? publicKey = null)
{
    private ReleaseManifest Read(string file) => SignedRelease.Verify(File.ReadAllBytes(file), publicKey);

    public void Apply(Action verifyLaunch)
    {
        using var exclusive = paths.Lock();
        if (File.Exists(paths.Work("pending"))) { Restore(); return; }
        var current = Read(paths.Live(Name));
        var target = Read(paths.Staged(Name));
        if (ParseVersion(target.Version) <= ParseVersion(current.Version)) throw new InvalidDataException("Stale update.");
        var known = current.Files.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changed = new List<GameFile>();
        foreach (var file in target.Files)
        {
            var live = paths.Live(file.Path);
            if (Matches(live, file.Sha256)) continue;
            if (!known.Contains(file.Path) && File.Exists(live))
                throw new IOException("An unmanaged file would be overwritten.");
            if (!Matches(paths.Staged(file.Path), file.Sha256))
                throw new InvalidDataException("Invalid staged file.");
            changed.Add(file);
        }

        paths.ClearWork("backup", "added");
        InstallPaths.EnsureParent(paths.Saved(Name));
        File.Copy(paths.Live(Name), paths.Saved(Name));
        File.Copy(paths.Staged(Name), paths.Work("next"), true);
        File.Move(paths.Work("next"), paths.Work("pending"));
        try
        {
            foreach (var file in changed)
            {
                var live = paths.Live(file.Path);
                if (File.Exists(live))
                {
                    InstallPaths.EnsureParent(paths.Saved(file.Path));
                    File.Replace(paths.Staged(file.Path), live, paths.Saved(file.Path));
                }
                else
                {
                    string flag = paths.Work("added/" + file.Path);
                    InstallPaths.EnsureParent(flag);
                    File.WriteAllText(flag, "");
                    InstallPaths.EnsureParent(live);
                    File.Move(paths.Staged(file.Path), live);
                }
            }
            known.ExceptWith(target.Files.Select(f => f.Path));
            foreach (string name in known)
            {
                if (!File.Exists(paths.Live(name))) continue;
                InstallPaths.EnsureParent(paths.Saved(name));
                File.Move(paths.Live(name), paths.Saved(name));
            }
            File.Move(paths.Staged(Name), paths.Live(Name), true);
            verifyLaunch();
            File.Delete(paths.Work("pending"));
        }
        catch
        {
            Restore();
            throw;
        }
        paths.ClearWork("backup", "added", "stage", "cache");
    }

    public void Recover()
    {
        using var exclusive = paths.Lock();
        if (File.Exists(paths.Work("pending"))) Restore();
    }

    private void Restore()
    {
        var current = Read(paths.Saved(Name));
        var target = Read(paths.Work("pending"));
        foreach (var file in target.Files)
            if (File.Exists(paths.Work("added/" + file.Path)) && Matches(paths.Live(file.Path), file.Sha256))
                File.Delete(paths.Live(file.Path));
        foreach (var file in current.Files)
            if (File.Exists(paths.Saved(file.Path)))
                File.Move(paths.Saved(file.Path), paths.Live(file.Path), true);
        File.Copy(paths.Saved(Name), paths.Live(Name), true);
        File.Delete(paths.Work("pending"));
        paths.ClearWork("backup", "added");
    }
}
