using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using YokkoNeko.Library.Selection;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

// Stream a synthetic OSZ or ZIP over real sockets. Only this test handler connects to the loopback listener.
internal static class LocalTransferChecks
{
    public static async Task Run(string root, ChartOffer offer, byte[] payload)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token = limit.Token;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var key = ECDsa.Create();
        var request = new CertificateRequest("CN=Yokko Download Test", key, HashAlgorithmName.SHA256);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        // Windows Schannel needs a key handle from a PFX for server authentication.
        using var cert = new X509Certificate2(generated.Export(X509ContentType.Pfx));
        using var feed = new ChartFeed(new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, peer, _, _) => cert.Equals(peer)
            },
            ConnectCallback = async (_, cancellation) =>
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(listener.LocalEndpoint, cancellation);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch { socket.Dispose(); throw; }
            }
        });
        string directory = Path.Combine(root, "loopback");
        var store = new DownloadedCharts(directory);
        var downloads = new ChartDownloads(feed, store);
        var progress = new List<TransferProgress>();
        var serving = Serve();
        var install = downloads.InstallAsync(offer, progress.Add, token);
        if (await Task.WhenAny(install, serving) == serving) await serving;
        var result = await install;
        await serving;
        var primary = offer.Sources[0];
        var backup = offer.Sources[1];
        string extension = offer.IsOsuPack ? ".zip" : ".osz";
        string file = Directory.EnumerateFiles(DownloadedCharts.Folder(directory), "*" + extension, SearchOption.AllDirectories).Single();
        if (result.Existing || result.Title != (offer.IsOsuPack ? offer.Title : "Local osu!") || !store.Contains(offer) ||
            !File.ReadAllBytes(file).SequenceEqual(payload) || Directory.EnumerateFiles(Path.Combine(directory, "incoming")).Any() ||
            !progress.Any(p => p.Source == primary.Name && p.Received > 0 && p.Received < p.Total) ||
            !progress.Any(p => p.Source == backup.Name && p.Received == payload.Length && p.Total < 0) ||
            !progress.Last().Checking || progress.Last().Source != backup.Name)
            throw new Exception("Interrupted HTTPS download must restart cleanly and install the exact fallback archive.");
        Console.WriteLine($"Local HTTPS: redirect, interrupted stream, chunked fallback and exact {extension} installation passed.");

        async Task Serve()
        {
            string[] paths = [offer.Sources[0].Address.PathAndQuery, "/test.osz", offer.Sources[1].Address.PathAndQuery];
            for (int i = 0; i < paths.Length; i++)
            {
                using var connection = await listener.AcceptTcpClientAsync(token);
                await using var stream = new SslStream(connection.GetStream());
                await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = cert }, token);
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                if (await reader.ReadLineAsync(token) != "GET " + paths[i] + " HTTP/1.1")
                    throw new Exception("Unexpected request to test mirror");
                while (await reader.ReadLineAsync(token) is { Length: > 0 }) { }
                ValueTask Send(string value) => stream.WriteAsync(Encoding.ASCII.GetBytes(value), token);
                if (i == 0)
                    await Send("HTTP/1.1 302 Found\r\nLocation: https://cdn.example.org/test.osz\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                else if (i == 1)
                {
                    await Send($"HTTP/1.1 200 OK\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(payload.AsMemory(0, payload.Length / 2), token);
                }
                else
                {
                    await Send("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\nContent-Type: application/octet-stream\r\nConnection: close\r\n\r\n");
                    await Send("2\r\nPK\r\n" + (payload.Length - 2).ToString("X") + "\r\n");
                    await stream.WriteAsync(payload.AsMemory(2), token);
                    await Send("\r\n0\r\n\r\n");
                }
            }
        }
    }
}
