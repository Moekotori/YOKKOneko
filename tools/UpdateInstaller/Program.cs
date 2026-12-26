using System.Diagnostics;
using YokkoNeko.Updates;
using static YokkoNeko.Updates.ReleaseManifest;

var folder = new DirectoryInfo(AppContext.BaseDirectory);
bool detached = folder.Name == ".neko-update";
bool relaunch = !detached || args is not [_, _, "--no-relaunch"];
var paths = new InstallPaths(detached ? folder.Parent!.FullName : folder.FullName);
try
{
    if (!detached)
    {
        if (File.Exists(paths.Work("pending"))) InstallerLaunch.Start(paths, true);
        else Launch(false);
        return;
    }
    if (args.Length >= 2 && int.TryParse(args[1], out int pid))
    {
        try
        {
            using var parent = Process.GetProcessById(pid);
            if (!parent.WaitForExit(30000)) return;
        }
        catch (ArgumentException) { } // Already closed.
    }
    var transaction = new InstallTransaction(paths);
    if (args is ["apply", _, ..]) transaction.Apply(() => Launch(true));
    else transaction.Recover();
    if (relaunch) Launch(false);
}
catch (Exception e)
{
    var log = paths.Work("last-error.log");
    InstallPaths.EnsureParent(log);
    File.WriteAllText(log, e.ToString());
    if (detached && relaunch && !File.Exists(paths.Work("pending"))) Launch(false);
    Environment.ExitCode = 1;
}

void Launch(bool probe)
{
    var start = new ProcessStartInfo(paths.Live(Game)) { WorkingDirectory = paths.Root, UseShellExecute = false };
    if (!probe)
    {
        using var game = Process.Start(start);
        return;
    }
    string marker = paths.Work("probe");
    File.Delete(marker);
    var profile = paths.Work("probe-profile");
    Directory.CreateDirectory(profile);
    start.Environment["APPDATA"] = profile;
    start.Environment["LOCALAPPDATA"] = profile;
    start.Arguments = "--headless --audio-driver Dummy --quit-after 8";
    start.Environment["YOKKO_UPDATE_PROBE"] = "1";
    using var child = Process.Start(start) ?? throw new IOException("Cannot start updated game.");
    if (!child.WaitForExit(20000))
    {
        child.Kill();
        child.WaitForExit();
        throw new TimeoutException("Startup check timed out.");
    }
    var log = Path.Combine(profile, "Godot", "app_userdata", "YOKKO Neko", "logs", "godot.log");
    if (child.ExitCode != 0 || !File.Exists(marker) ||
        (File.Exists(log) && File.ReadLines(log).Any(line => line.StartsWith("ERROR:") || line.StartsWith("SCRIPT ERROR:"))))
        throw new IOException("Startup check failed.");
    File.Delete(marker);
    paths.ClearWork("probe-profile");
}
