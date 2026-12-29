using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Online;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Bridge;

// Opt-in, private invitation. Never queue an unbounded backlog on a slow link.
public partial class SpectatorBridge : Node
{
    [Signal] public delegate void UpdatedEventHandler(Dictionary snapshot, string error);
    [Signal] public delegate void SharingEndedEventHandler();
    private OnlineClient? client;
    private PlayBridge? round;
    private string code = "", title = "";
    private bool host;
    private CancellationTokenSource? lifetime;
    private bool busy;
    private double wait;
    public string Sharing() => host ? code : "";
    public void Bind(PlayBridge source) => round = source;
    public void Song(string value) => title = value.Length > 180 ? value[..180] : value;
    public override void _Ready() => SetProcess(false);

    public void ConnectStream(OnlineBridge account, string invite)
    {
        StopStream();
        client = account.Client;
        if (client == null) return;
        host = invite.Length == 0;
        code = invite;
        lifetime = new();
        wait = 0;
        SetProcess(true);
    }

    public void StopStream()
    {
        bool wasSharing = Sharing() != "";
        SetProcess(false);
        lifetime?.Cancel();
        lifetime?.Dispose();
        lifetime = null;
        if (client != null && host && code != "") _ = CloseStream(client, code);
        client = null;
        host = busy = false;
        code = "";
        if (wasSharing) EmitSignal(SignalName.SharingEnded);
    }

    private static async Task CloseStream(OnlineClient account, string invite)
    {
        try { await account.Live(new("close", invite), default).ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { }
    }

    public override void _Process(double delta)
    {
        wait -= delta;
        if (wait > 0 || busy || lifetime == null || client == null) return;
        var frame = host && code != "" ? LiveCapture.Read(round?.Live) : null;
        wait = host && frame == null ? 1 : .65;
        var request = host ? code == "" ? new LiveRequest("open") : new LiveRequest("push", code, frame == null ? "" : title, frame)
            : new LiveRequest("watch", code);
        Send(client, request, lifetime.Token);
    }

    private async void Send(OnlineClient account, LiveRequest request, CancellationToken token)
    {
        busy = true;
        try
        {
            var response = await Task.Run(() => account.Live(request, token), token);
            if (token.IsCancellationRequested) return;
            busy = false;
            if (host && code != "") return;
            code = response.Code;
            Dictionary info = new() { ["code"] = code, ["player"] = response.Player, ["title"] = response.Title,
                ["seq"] = response.Sequence, ["hosting"] = host };
            if (!host && response.Frame is { Keys: 4 or 7 } f)
            {
                info["lanes"] = f.Keys;
                info["ms"] = f.Time;
                info["end"] = f.End;
                info["score"] = f.Score;
                info["accuracy"] = f.Accuracy * 100;
                info["combo"] = f.Combo;
                info["down"] = f.Down;
                info["rate"] = f.Rate;
                info["notes"] = f.Notes;
                info["hits"] = f.Hits;
            }
            EmitSignal(SignalName.Updated, info, "");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (token.IsCancellationRequested) return;
            StopStream();
            EmitSignal(SignalName.Updated, new Dictionary(), e is OnlineException ? e.Message : "connection");
        }
    }

    public override void _ExitTree() => StopStream();
}
