using System.Net;
using System.Net.WebSockets;
using YokkoNeko.Runtime.Broadcast;

namespace YokkoNeko.Broadcast;

internal static class LiveSocket
{
    public static async Task Send(HttpListenerContext request, LiveFeed feed, Fields fields, int hz, CancellationToken stop)
    {
        var connection = await request.AcceptWebSocketAsync(null).ConfigureAwait(false);
        using var socket = connection.WebSocket;
        using var session = CancellationTokenSource.CreateLinkedTokenSource(stop);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1d / hz));
        using var encoder = new LiveJson();
        // A read-only feed: receive a close handshake or reject incoming application data.
        var closed = WatchClose(socket, session.Token);
        long last = -1;
        try
        {
            do
            {
                if (closed.IsCompleted || socket.State != WebSocketState.Open) break;
                var frame = feed.Read();
                if (last == frame.Sequence) continue;
                last = frame.Sequence;
                var payload = encoder.Encode(frame, fields);
                session.CancelAfter(TimeSpan.FromSeconds(4));
                await socket.SendAsync(payload, WebSocketMessageType.Text, true, session.Token).ConfigureAwait(false);
                session.CancelAfter(Timeout.Infinite);
            }
            while (await timer.WaitForNextTickAsync(session.Token).ConfigureAwait(false));
            if (socket.State is WebSocketState.CloseReceived or WebSocketState.Open)
            {
                session.CancelAfter(TimeSpan.FromSeconds(1));
                await socket.CloseOutputAsync(socket.State == WebSocketState.CloseReceived
                    ? WebSocketCloseStatus.NormalClosure : WebSocketCloseStatus.PolicyViolation,
                    "", session.Token).ConfigureAwait(false);
            }
        }
        finally
        {
            await session.CancelAsync().ConfigureAwait(false);
            try { await closed.ConfigureAwait(false); }
            catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException) { }
        }
    }

    private static async Task WatchClose(WebSocket socket, CancellationToken token) =>
        await socket.ReceiveAsync(new Memory<byte>(new byte[64]), token).ConfigureAwait(false);
}
