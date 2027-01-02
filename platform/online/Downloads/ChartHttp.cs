using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

internal sealed class ChartHttp : IDisposable
{
    private const int MetadataLimit = 2 << 20;
    internal const int PackageLimit = ChartDownloads.PackageLimit;
    private static readonly TimeSpan HeaderTimeout = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan PackageRouteTimeout = TimeSpan.FromSeconds(32);
    private static readonly TimeSpan PackageIdleTimeout = TimeSpan.FromSeconds(30);
    private readonly HttpClient client;

    public ChartHttp(HttpMessageHandler? handler)
    {
        client = new(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(3),
            ConnectCallback = ConnectPublic
        }) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("YOKKO/1.0");
    }

    public static bool Allowed(Uri url) =>
        url is { IsAbsoluteUri: true, Scheme: "https", IsLoopback: false, UserInfo.Length: 0 } &&
        url.AbsoluteUri.Length <= 4096 && url.HostNameType == UriHostNameType.Dns && url.Host.Contains('.') &&
        // This former BMS host now redirects ZIP links to a gambling site.
        !url.IdnHost.TrimEnd('.').Equals("csport.me", StringComparison.OrdinalIgnoreCase) &&
        (url.IsDefaultPort || url.Host.EndsWith(".sayobot.cn", StringComparison.OrdinalIgnoreCase));

    // Artist-provided URLs and every redirect use the actual, checked addresses for the socket.
    private static async ValueTask<Stream> ConnectPublic(SocketsHttpConnectionContext context, CancellationToken token)
    {
        var endpoint = context.DnsEndPoint;
        var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, token).ConfigureAwait(false);
        var candidates = Array.FindAll(addresses, IsPublic);
        if (candidates.Length == 0) throw new DownloadException("link");
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(candidates, endpoint.Port, token).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch { socket.Dispose(); throw; }
    }

    private static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var b = address.GetAddressBytes();
        if (b.Length == 16) return b[0] is >= 0x20 and < 0x40 && !(b[0] == 0x20 && b[1] == 0x02);
        return b[0] is not (0 or 10 or 127 or >= 224) &&
            !(b[0] == 100 && b[1] is >= 64 and <= 127 || b[0] == 169 && b[1] == 254 ||
              b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 192 && b[1] is 0 or 168 ||
              b[0] == 198 && b[1] is 18 or 19);
    }

    public async Task<JsonDocument> JsonAsync(string url, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        await ReadAsync(new Uri(url), buffer, null, token).ConfigureAwait(false);
        try { return JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length)); }
        catch (JsonException) { throw new DownloadException("service"); }
    }

    public async Task ReadAsync(Uri address, Stream output, Action<TransferProgress>? progress, CancellationToken token,
        int metadataLimit = MetadataLimit, bool eventPage = false)
    {
        bool package = progress != null;
        var cap = package ? PackageLimit : metadataLimit;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        // The mirror and its storage host may each need a new DNS lookup and TLS handshake.
        timeout.CancelAfter(package ? PackageRouteTimeout : HeaderTimeout);
        using var response = await GetAsync(address, timeout.Token, !eventPage).ConfigureAwait(false);
        if (package) timeout.CancelAfter(PackageIdleTimeout);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            bool busy = response.StatusCode == HttpStatusCode.TooManyRequests;
            throw new DownloadException(busy ? "busy" : package ? "unavailable" : "service",
                busy || (int)response.StatusCode is 404 or 408 or >= 500);
        }

        var content = response.Content;
        bool html = content.Headers.ContentType?.MediaType is "text/html" or "application/xhtml+xml";
        if (html != eventPage || eventPage && package)
            throw new DownloadException(package ? "webpage" : "service");
        long length = content.Headers.ContentLength ?? -1;
        if (length > cap) throw new DownloadException(package ? "size" : "service");
        await using var stream = await content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        var buffer = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            long received = 0;
            while (true)
            {
                if (package) timeout.CancelAfter(PackageIdleTimeout);
                int count;
                try { count = await stream.ReadAsync(buffer.AsMemory(0, 65536), timeout.Token).ConfigureAwait(false); }
                catch (IOException e) { throw new HttpRequestException("issue.network.interrupted", e); }
                if (count == 0) break;
                if (received + count > cap) throw new DownloadException(package ? "size" : "service");
                if (package && received < 4)
                {
                    int n = Math.Min(count, 4 - (int)received);
                    if (!buffer.AsSpan(0, n).SequenceEqual("PK\x03\x04"u8.Slice((int)received, n)))
                        throw new DownloadException("archive");
                }
                await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token).ConfigureAwait(false);
                received += count;
                progress?.Invoke(new(received, length));
            }
            if (received < 4 && package || length >= 0 && length != received)
                throw new DownloadException(package ? "archive" : "service");
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }

    private async Task<HttpResponseMessage> GetAsync(Uri address, CancellationToken token, bool redirects)
    {
        using var hopTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        for (int hop = 0; hop <= 5; hop++)
        {
            if (!Allowed(address)) throw new DownloadException("link");
            hopTimeout.CancelAfter(HeaderTimeout);
            var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, hopTimeout.Token)
                .ConfigureAwait(false);
            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)) return response;
            using (response)
            {
                if (!redirects || response.Headers.Location is not { } location || !Uri.TryCreate(address, location, out var next))
                    throw new DownloadException("link");
                address = next;
            }
        }
        throw new DownloadException("link");
    }

    public void Dispose() => client.Dispose();
}
