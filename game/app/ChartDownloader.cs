using Godot;
using System.Threading;
using System.Threading.Tasks;
using YokkoNeko.Core.Dans;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;

namespace YokkoNeko.App;

public partial class ChartDownloader : Bridge.DownloadBridge
{
    private const string Preferences = "user://downloads.cfg";
    private ChartFeed? feed;

    public override void _Ready()
    {
        feed = new ChartFeed();
        BrowserPackages? browser = null;
        if (System.OperatingSystem.IsWindows() && SynchronizationContext.Current is { } context)
        {
            browser = new(OS.GetSystemDir(OS.SystemDir.Downloads), (address, token) =>
            {
                var opened = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                context.Post(_ => opened.TrySetResult(!token.IsCancellationRequested && IsInsideTree() &&
                    OS.ShellOpen(address.AbsoluteUri) == Error.Ok), null);
                return opened.Task.WaitAsync(token);
            });
        }
        Downloads = new(feed, new DownloadedCharts(ProjectSettings.GlobalizePath("user://song-select")), browser);
        using var settings = new ConfigFile();
        if (settings.Load(Preferences) == Error.Ok)
        {
            string name = settings.GetValue("osu", "mirror", "").AsString();
            if (System.Array.IndexOf(OsuMirrors.Names, name) >= 0) PreferredMirror = name;
        }
    }

    public string[] MirrorNames() => OsuMirrors.Names;

    public bool InstallDan(int setId) => DanPacks.Find(setId) is { } pack && Enqueue(OsuMirrors.Course(pack));
    public bool InstallBmsGrade(Bridge.DanBridge browser, int id, int slot = -1) =>
        EnqueueBatch(browser.GradeOffers(id, slot));
    public string GetMirror() => PreferredMirror;

    public void SetMirror(string name)
    {
        if (name == PreferredMirror || name != "" && System.Array.IndexOf(OsuMirrors.Names, name) < 0) return;
        PreferredMirror = name;
        using var settings = new ConfigFile();
        if (FileAccess.FileExists(Preferences)) settings.Load(Preferences);
        settings.SetValue("osu", "mirror", name);
        if (settings.Save(Preferences) != Error.Ok) GD.PushWarning(Tr("issue.settings.mirror"));
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        feed?.Dispose();
    }
}
