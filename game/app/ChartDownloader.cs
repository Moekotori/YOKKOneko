using Godot;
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
        Downloads = new(feed, new DownloadedCharts(ProjectSettings.GlobalizePath("user://song-select")));
        using var settings = new ConfigFile();
        if (settings.Load(Preferences) == Error.Ok)
        {
            string name = settings.GetValue("osu", "mirror", "").AsString();
            if (System.Array.IndexOf(OsuMirrors.Names, name) >= 0) PreferredMirror = name;
        }
    }

    public string[] MirrorNames() => OsuMirrors.Names;
    public string GetMirror() => PreferredMirror;

    public void SetMirror(string name)
    {
        if (name == PreferredMirror || name != "" && System.Array.IndexOf(OsuMirrors.Names, name) < 0) return;
        PreferredMirror = name;
        using var settings = new ConfigFile();
        if (FileAccess.FileExists(Preferences)) settings.Load(Preferences);
        settings.SetValue("osu", "mirror", name);
        if (settings.Save(Preferences) != Error.Ok) GD.PushWarning("Could not save the download mirror.");
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        feed?.Dispose();
    }
}
