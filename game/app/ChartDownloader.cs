using Godot;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;

namespace YokkoNeko.App;

public partial class ChartDownloader : Bridge.DownloadBridge
{
    private ChartFeed? feed;

    public override void _Ready()
    {
        feed = new ChartFeed();
        Downloads = new(feed, new DownloadedCharts(ProjectSettings.GlobalizePath("user://song-select")));
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        feed?.Dispose();
    }
}
