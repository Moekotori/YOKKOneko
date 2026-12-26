using System.Diagnostics;
using System.IO.Compression;
using YokkoNeko.Updates;
using static YokkoNeko.Updates.ReleaseManifest;

internal static class PackageCheck
{
    // Exercise the real single-file helper and real game probe without opening a window.
    public static async Task Run(string oldZip, string assets)
    {
        var paths = new InstallPaths(Directory.CreateTempSubdirectory("neko-package-").FullName);
        try
        {
            ZipFile.ExtractToDirectory(oldZip, paths.Root);
            byte[] manifest = File.ReadAllBytes(Path.Combine(assets, Name));
            var next = SignedRelease.Verify(manifest);
            var pack = File.ReadAllBytes(Path.Combine(assets, "windows.bin"));
            if (Hash(pack) != next.PackSha256) throw new InvalidDataException("Bad pack.");
            var host = new ReleaseHost(manifest, pack, next.Version) { Truncate = true };
            using var http = new HttpClient(host);
            var source = new ReleaseSource(http);
            var update = await source.Check(paths, default) ?? throw new InvalidDataException("Expected a newer version.");
            await new UpdateStaging(paths, source).Prepare(update, (_, _) => { }, default);
            var helper = paths.Work("Apply.exe");
            using (var zip = ZipFile.OpenRead(Directory.GetFiles(assets, "*.zip").Single()))
                zip.GetEntry(Installer)!.ExtractToFile(helper);
            if (!Matches(helper, next.Files.Single(f => f.Path == Installer).Sha256)) throw new InvalidDataException();
            using var process = Process.Start(new ProcessStartInfo(helper)
            {
                UseShellExecute = false, WorkingDirectory = paths.Root,
                ArgumentList = { "apply", int.MaxValue.ToString(), "--no-relaunch" }
            })!;
            if (!process.WaitForExit(26000)) throw new TimeoutException();
            if (process.ExitCode != 0) throw new Exception(File.ReadAllText(paths.Work("last-error.log")));
            if (!File.ReadAllBytes(paths.Live(Name)).SequenceEqual(manifest) ||
                next.Files.Any(file => !Matches(paths.Live(file.Path), file.Sha256)))
                throw new InvalidDataException("Package mismatch.");
            Console.WriteLine($"{update.Current.Version} -> {next.Version}: {host.Transferred} of {pack.Length} bytes, " +
                $"resumed={host.Resumed}, {next.Files.Length} files and game startup verified.");
        }
        finally { Directory.Delete(paths.Root, true); }
    }
}
