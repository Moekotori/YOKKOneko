using System.Net;
using System.Net.WebSockets;
using YokkoNeko.Runtime.Broadcast;

namespace YokkoNeko.Broadcast;

// One explicitly enabled desktop listener. Native clients may omit Origin.
// Browser pages and WebSocket upgrades must originate on this same listener.
public sealed class LoopbackServer : IDisposable
{
    public const int DefaultPort = 24056;
    private readonly HttpListener listener = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly LiveFeed feed;
    private readonly string host;
    public string Url => $"http://{host}/";
    private int sockets;
    private bool disposed;
    public Task Completion { get; }

    public LoopbackServer(LiveFeed source, int port = DefaultPort)
    {
        if (port is < 1024 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        feed = source;
        host = $"127.0.0.1:{port}";
        listener.Prefixes.Add(Url);
        try { listener.Start(); }
        catch { listener.Close(); lifetime.Dispose(); throw; }
        Completion = Task.Run(Accept);
    }

    private async Task Accept()
    {
        var clients = new List<Task>(24);
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                var context = await listener.GetContextAsync().ConfigureAwait(false);
                clients.RemoveAll(static t => t.IsCompleted);
                if (clients.Count >= 24)
                {
                    context.Response.StatusCode = 503;
                    context.Response.Close();
                    continue;
                }
                clients.Add(Serve(context, lifetime.Token));
            }
        }
        catch (Exception e) when (e is ObjectDisposedException or HttpListenerException or InvalidOperationException) { }
        finally
        {
            await lifetime.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(clients).ConfigureAwait(false);
            lifetime.Dispose();
        }
    }

    private bool Allowed(HttpListenerRequest request)
    {
        var origin = request.Headers["Origin"];
        return IPAddress.IsLoopback(request.RemoteEndPoint.Address) && request.UserHostName == host
            && (origin == null || origin == $"http://{host}")
            && request.Headers["Sec-Fetch-Site"] is null or "none" or "same-origin";
    }

    private static bool Parse(HttpListenerRequest request, out Fields fields, out int hz)
    {
        var query = request.QueryString;
        fields = Fields.All;
        hz = 30;
        if (query["hz"] is string value && (!int.TryParse(value, out hz) || hz is < 1 or > 60)) return false;
        if (query["fields"] is not string list) return true;
        fields = 0;
        foreach (string key in list.Split(','))
        {
            Fields part = key switch
            {
                "song" => Fields.Song, "play" => Fields.Play, "keys" => Fields.Keys,
                "timing" => Fields.Timing, "training" => Fields.Training, "curve" => Fields.Curve,
                _ => 0
            };
            if (part == 0) return false;
            fields |= part;
        }
        return fields != 0;
    }

    private async Task Serve(HttpListenerContext context, CancellationToken stop)
    {
        var request = context.Request;
        var response = context.Response;
        bool upgraded = false;
        try
        {
            if (!Allowed(request)) { response.StatusCode = 403; return; }
            if (request.HttpMethod != "GET" || request.HasEntityBody) { response.StatusCode = 405; return; }
            string path = request.Url?.AbsolutePath ?? "";
            if (path == "/ws/v1" && request.IsWebSocketRequest)
            {
                if (!Parse(request, out var fields, out int hz)) { response.StatusCode = 400; return; }
                if (Interlocked.Increment(ref sockets) > 8)
                {
                    Interlocked.Decrement(ref sockets);
                    response.StatusCode = 503;
                    return;
                }
                upgraded = true;
                try { await LiveSocket.Send(context, feed, fields, hz, stop).ConfigureAwait(false); }
                finally { Interlocked.Decrement(ref sockets); }
                return;
            }

            response.Headers["Cache-Control"] = "no-store";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            response.Headers["Content-Security-Policy"] =
                $"default-src 'self'; connect-src 'self' ws://{host}; style-src 'self' 'unsafe-inline'; " +
                "object-src 'none'; base-uri 'none'; frame-ancestors 'self'";
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            if (path == "/api/v1/state")
            {
                if (!Parse(request, out var fields, out _)) { response.StatusCode = 400; return; }
                using var json = new LiveJson();
                var bytes = json.Encode(feed.Read(), fields);
                response.ContentType = "application/json; charset=utf-8";
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes, timeout.Token).ConfigureAwait(false);
            }
            else await OverlayFiles.Serve(response, path, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or WebSocketException or HttpListenerException or
            OperationCanceledException or InvalidOperationException or ArgumentException)
        {
            response.Abort();
        }
        finally
        {
            if (!upgraded) response.Close();
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { lifetime.Cancel(); } catch (ObjectDisposedException) { }
        listener.Close();
    }
}
