using Godot;
using YokkoNeko.Bridge;
#if GODOT_WINDOWS
using System.Net;
using YokkoNeko.Broadcast;
using YokkoNeko.Runtime.Broadcast;
#endif

namespace YokkoNeko.App;

// Owned by the app, independently of play-page recreation or HUD visibility.
public partial class WindowsBroadcast : Node
{
    private const string Settings = "user://broadcast.cfg";
    private readonly BroadcastTap tap = new();
    public bool Running => tap.Feed != null;
    public int Port { get; private set; }
    public string Url => $"http://127.0.0.1:{Port}/";
    public string SocketUrl => $"ws://127.0.0.1:{Port}/ws/v1";
    public string Issue { get; private set; } = "";

    public void Bind(PlayBridge bridge) => bridge.Broadcast = tap;
#if GODOT_WINDOWS
    private LoopbackServer? server;
    public override void _Ready()
    {
        using var config = new ConfigFile();
        Port = LoopbackServer.DefaultPort;
        if (config.Load(Settings) != Error.Ok) return;
        var port = config.GetValue("local", "port", Port);
        if (port.VariantType == Variant.Type.Int && port.AsInt32() is >= 1024 and <= 65535)
            Port = port.AsInt32();
        var enabled = config.GetValue("local", "enabled", false);
        if (enabled.VariantType == Variant.Type.Bool && enabled.AsBool()) Open();
    }

    private void Open()
    {
        try
        {
            var feed = new LiveFeed();
            server = new LoopbackServer(feed, Port);
            tap.Feed = feed;
        }
        catch (HttpListenerException) { Issue = "broadcast.busy"; }
    }

    public void SetEnabled(bool enable, int port)
    {
        if (port is < 1024 or > 65535) return;
        Stop();
        Issue = "";
        Port = port;
        if (enable) Open();
        using var config = new ConfigFile();
        config.SetValue("local", "enabled", Running);
        config.SetValue("local", "port", Port);
        if (config.Save(Settings) != Error.Ok) Issue = "studio.save_error";
    }

    private void Stop()
    {
        tap.Feed = null;
        server?.Dispose();
        server = null;
    }

    public override void _ExitTree() => Stop();
#endif
}
