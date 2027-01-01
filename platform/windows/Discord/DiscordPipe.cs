using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace YokkoNeko.Windows.Discord;

// One outstanding read, one writer. Even PONG goes through the session's write loop.
internal sealed class DiscordPipe(string name, Action<JsonElement, string?> dispatch) : IDisposable
{
    private readonly NamedPipeClientStream pipe = new(".", name, PipeDirection.InOut,
        PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    internal async Task Open(string id, CancellationToken token)
    {
        await pipe.ConnectAsync(0, token);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(4000);
        await Write(0, JsonSerializer.SerializeToUtf8Bytes(new { v = 1, client_id = id }), timeout.Token);
        while (!await Accept(await Read(timeout.Token), null, timeout.Token)) { }
        foreach (string evt in new[] { "ACTIVITY_JOIN", "ACTIVITY_SPECTATE", "ACTIVITY_JOIN_REQUEST" })
            await Write(1, JsonSerializer.SerializeToUtf8Bytes(new
                { cmd = "SUBSCRIBE", evt, args = new { }, nonce = "event-" + evt }), timeout.Token);
    }

    internal Task Respond(JoinReply reply, CancellationToken token) => Write(1, JsonSerializer.SerializeToUtf8Bytes(new
    {
        cmd = reply.Accept ? "SEND_ACTIVITY_JOIN_INVITE" : "CLOSE_ACTIVITY_REQUEST",
        args = new { user_id = reply.User }, nonce = "event-" + Guid.NewGuid().ToString("N")
    }), token);

    internal Task Set(DiscordActivity? activity, string nonce, CancellationToken token)
    {
        // The clear command must contain an explicit null.
        var args = new { pid = Environment.ProcessId, activity };
        return Write(1, JsonSerializer.SerializeToUtf8Bytes(
            new { cmd = "SET_ACTIVITY", args, nonce }, activity == null ? null : Json), token);
    }

    private async Task Write(int op, byte[] body, CancellationToken token)
    {
        byte[] packet = new byte[8 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(packet, op);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(4), body.Length);
        body.CopyTo(packet, 8);
        await pipe.WriteAsync(packet, token);
    }

    internal async Task<(int Op, byte[] Body)> Read(CancellationToken token)
    {
        byte[] header = new byte[8];
        await pipe.ReadExactlyAsync(header, token);
        int op = BinaryPrimitives.ReadInt32LittleEndian(header);
        int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        if (length is < 0 or > 65536 || op is not (1 or 3 or 4)) throw new IOException();
        byte[] body = new byte[length];
        await pipe.ReadExactlyAsync(body, token);
        return (op, body);
    }

    internal async Task<bool> Accept((int Op, byte[] Body) frame, string? nonce, CancellationToken token)
    {
        if (frame.Op == 3) await Write(4, frame.Body, token);
        if (frame.Op != 1) return false;
        using var doc = JsonDocument.Parse(frame.Body);
        var root = doc.RootElement;
        var evt = root.TryGetProperty("evt", out var value) ? value.GetString() : null;
        string? id = root.TryGetProperty("nonce", out var reply) ? reply.GetString() : null;
        // Unsupported subscriptions must not take down ordinary presence.
        if (id?.StartsWith("event-", StringComparison.Ordinal) == true) return false;
        if (evt == "ERROR") throw new InvalidDataException();
        if (nonce == null) return evt == "READY";
        if (evt != null) dispatch(root, evt);
        return id == nonce;
    }

    public void Dispose() => pipe.Dispose();
}
