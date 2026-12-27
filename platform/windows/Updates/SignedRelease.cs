using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace YokkoNeko.Updates;

public sealed record SignedRelease(byte[] Payload, byte[] Signature)
{
    public static byte[] Sign(ReleaseManifest release, ECDsa key)
    {
        release.Validate();
        var payload = JsonSerializer.SerializeToUtf8Bytes(release, ReleaseJson.Default.ReleaseManifest);
        var signature = key.SignData(payload, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return JsonSerializer.SerializeToUtf8Bytes(new SignedRelease(payload, signature), ReleaseJson.Default.SignedRelease);
    }

    public static ReleaseManifest Verify(byte[] bytes, byte[]? publicKey = null)
    {
        if (bytes.Length > ReleaseManifest.MaxBytes) throw new InvalidDataException("issue.update.manifest");
        var signed = JsonSerializer.Deserialize(bytes, ReleaseJson.Default.SignedRelease)
            ?? throw new InvalidDataException("issue.update.envelope");
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(publicKey ?? PinnedKey(), out _);
        if (signed.Payload is null || signed.Signature is null ||
            !key.VerifyData(signed.Payload, signed.Signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))
            throw new CryptographicException("issue.update.signature");
        var release = JsonSerializer.Deserialize(signed.Payload, ReleaseJson.Default.ReleaseManifest)
            ?? throw new InvalidDataException("issue.update.missing");
        release.Validate();
        return release;
    }

    private static byte[] PinnedKey()
    {
        using var reader = new StreamReader(typeof(SignedRelease).Assembly.GetManifestResourceStream("release.pub")!);
        return Convert.FromBase64String(reader.ReadToEnd());
    }
}

[JsonSerializable(typeof(ReleaseManifest))]
[JsonSerializable(typeof(SignedRelease))]
internal partial class ReleaseJson : JsonSerializerContext;
