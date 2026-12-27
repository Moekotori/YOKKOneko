using System.Diagnostics;
using static YokkoNeko.Updates.ReleaseManifest;

namespace YokkoNeko.Updates;

public static class InstallerLaunch
{
    public static void Start(InstallPaths paths, bool recover)
    {
        var local = SignedRelease.Verify(File.ReadAllBytes(paths.Live(Name)));
        string copy = paths.Work("Apply.exe");
        InstallPaths.EnsureParent(copy);
        File.Copy(paths.Live(Installer), copy, true);
        if (!Matches(copy, local.Files.Single(f => f.Path == Installer).Sha256))
            throw new InvalidDataException("issue.update.installer");
        using var process = Process.Start(new ProcessStartInfo(copy)
        {
            WorkingDirectory = paths.Root, UseShellExecute = false,
            ArgumentList = { recover ? "recover" : "apply", Environment.ProcessId.ToString() }
        }) ?? throw new IOException("issue.update.launch");
    }
}
