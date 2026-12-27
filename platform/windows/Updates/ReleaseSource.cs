using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using static YokkoNeko.Updates.ReleaseManifest;

namespace YokkoNeko.Updates;

public sealed record AvailableUpdate(ReleaseManifest Current, ReleaseManifest Target, byte[] Signed)
{
    public long DownloadBytes
    {
        get
        {
            var known = Current.Files.SelectMany(f => f.Blocks).Select(b => b.Sha256).ToHashSet();
            return Target.Files.SelectMany(f => f.Blocks).Where(b => !known.Contains(b.Sha256)).Sum(b => (long)b.Packed);
        }
    }
}

public sealed class ReleaseSource(HttpClient http, byte[]? publicKey = null)
{
    private const string Primary = "https://github.com/Moekotori/YOKKOneko/releases/";
    private const string Mirror = "https://echonagi.com/yokko-neko/windows/";
    private bool preferMirror;

    public async Task<AvailableUpdate?> Check(InstallPaths paths, CancellationToken token)
    {
        var current = SignedRelease.Verify(File.ReadAllBytes(paths.Live(Name)), publicKey);
        preferMirror = false;
        return await Fetch(Primary + "latest/download/" + Name, Mirror + Name, async (url, ct) =>
        {
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaxBytes) throw new InvalidDataException("issue.update.manifest");
            using var memory = new MemoryStream();
            using var input = await response.Content.ReadAsStreamAsync(ct);
            byte[] buffer = new byte[32768];
            int n;
            while ((n = await input.ReadAsync(buffer, ct)) != 0)
            {
                if (memory.Length + n > MaxBytes) throw new InvalidDataException("issue.update.manifest");
                memory.Write(buffer, 0, n);
            }
            var signed = memory.ToArray();
            var next = SignedRelease.Verify(signed, publicKey);
            return ParseVersion(next.Version) > ParseVersion(current.Version)
                ? new AvailableUpdate(current, next, signed) : null;
        }, token, 6);
    }

    // Only verified ranges from this immutable tag can contribute to a staged file.
    public Task<byte[]> Read(string version, Block block, string cache, CancellationToken token)
    {
        string asset = $"v{version}/windows.bin";
        return Fetch(Primary + "download/" + asset, Mirror + asset, async (url, ct) =>
        {
            using var partial = File.Open(cache, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (partial.Length > block.Packed) partial.SetLength(0);
            if (partial.Length < block.Packed)
            {
                long start = block.Offset + partial.Length, end = block.Offset + block.Packed - 1;
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Range = new RangeHeaderValue(start, end);
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                var range = response.Content.Headers.ContentRange;
                if (response.StatusCode != HttpStatusCode.PartialContent || range?.From != start ||
                    range.To != end || range.Unit != "bytes")
                    throw new InvalidDataException("issue.update.range");
                using var body = await response.Content.ReadAsStreamAsync(ct);
                partial.Position = partial.Length;
                byte[] buffer = new byte[32768];
                while (partial.Length < block.Packed)
                {
                    int count = (int)Math.Min(buffer.Length, block.Packed - partial.Length);
                    int got = await body.ReadAsync(buffer.AsMemory(0, count), ct);
                    if (got == 0) throw new EndOfStreamException("issue.update.short");
                    partial.Write(buffer, 0, got);
                }
            }
            byte[] packed = new byte[block.Packed], raw = new byte[block.Size];
            partial.Position = 0;
            partial.ReadExactly(packed);
            if (!BrotliDecoder.TryDecompress(packed, raw, out var written) ||
                written != raw.Length || Hash(raw) != block.Sha256)
            {
                partial.SetLength(0);
                throw new InvalidDataException("issue.update.verify");
            }
            return raw;
        }, token, 30);
    }

    private async Task<T> Fetch<T>(string primary, string mirror, Func<string, CancellationToken, Task<T>> read,
        CancellationToken token, int seconds)
    {
        bool first = preferMirror;
        for (int i = 0; ; i++)
        {
            token.ThrowIfCancellationRequested();
            bool backup = i == 0 ? first : !first;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
            try
            {
                var value = await read(backup ? mirror : primary, timeout.Token);
                preferMirror = backup;
                return value;
            }
            catch (Exception ex) when (i == 0 && !token.IsCancellationRequested &&
                ex is IOException or HttpRequestException or InvalidDataException or CryptographicException
                    or JsonException or OperationCanceledException)
            {
                // A timeout, invalid signature or incomplete response must never disable the other source.
            }
        }
    }
}
