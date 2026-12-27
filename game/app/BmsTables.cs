using Godot;
using YokkoNeko.Online.Downloads;

namespace YokkoNeko.App;

public partial class BmsTables : Bridge.TableBridge
{
    private readonly BmsTableFeed feed = new();

    public override void _Ready() =>
        Store = new(ProjectSettings.GlobalizePath("user://song-select/tables"), feed.Read);

    public override void _ExitTree()
    {
        base._ExitTree();
        feed.Dispose();
    }
}
