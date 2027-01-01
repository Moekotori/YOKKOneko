using System.Net;
using System.Net.Http.Headers;

internal sealed class ReleaseHost(byte[] manifest, byte[] pack, string version = "1.2.0") : HttpMessageHandler
{
    public byte[] Manifest = manifest;
    public bool BreakPrimaryIndex, CorruptData, Truncate, Resumed, UsedMirror;
    public long Transferred;
    public long? InterruptedAt;
    public readonly List<Uri> Requests = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var uri = request.RequestUri!;
        Requests.Add(uri);
        bool primary = uri.Host == "github.com";
        if (uri.AbsolutePath.EndsWith("windows.json"))
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(BreakPrimaryIndex && primary ? "bad"u8.ToArray() : Manifest)
            });

        if (!uri.AbsolutePath.EndsWith($"/v{version}/windows.bin")) throw new Exception("Intermediate version requested.");
        UsedMirror |= !primary;
        var range = request.Headers.Range!.Ranges.Single();
        var start = (int)range.From!.Value;
        var end = (int)range.To!.Value;
        var length = end - start + 1;
        if (Truncate && primary)
        {
            length /= 2;
            InterruptedAt = start + length;
            Truncate = false;
        }
        else if (!primary && start == InterruptedAt) Resumed = true;
        var bytes = pack.AsSpan(start, length).ToArray();
        if (CorruptData) bytes[^1] ^= 255;
        Transferred += length;
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, pack.Length);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = content });
    }
}
