using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using YokkoNeko.Online.Downloads;

// Only this test adapter routes package requests to our own TLS listener.
internal sealed class LocalDownloadServer : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly X509Certificate2 cert;
    public ChartFeed Feed { get; }

    public LocalDownloadServer()
    {
        listener.Start();
        using var key = ECDsa.Create();
        var request = new CertificateRequest("CN=Yokko Download Test", key, HashAlgorithmName.SHA256);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        // Windows Schannel needs a key handle from a PFX for server authentication.
        cert = new X509Certificate2(generated.Export(X509ContentType.Pfx));
        Feed = new ChartFeed(new SocketsHttpHandler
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
    }

    public async Task Respond(string path, Func<Stream, Task> send, CancellationToken token)
    {
        using var connection = await listener.AcceptTcpClientAsync(token);
        await using var stream = new SslStream(connection.GetStream());
        await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = cert }, token);
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        if (await reader.ReadLineAsync(token) != "GET " + path + " HTTP/1.1")
            throw new Exception("Unexpected request to test mirror");
        while (await reader.ReadLineAsync(token) is { Length: > 0 }) { }
        await send(stream);
    }

    public void Dispose()
    {
        Feed.Dispose();
        listener.Dispose();
        cert.Dispose();
    }
}
