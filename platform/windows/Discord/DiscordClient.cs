using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace YokkoNeko.Windows.Discord;

internal enum Connection { Waiting, Connected, Rejected }

// A single background owner retains only the latest request across Discord restarts.
internal sealed class DiscordClient
{
    private readonly Channel<DiscordActivity> changes = Channel.CreateBounded<DiscordActivity>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly CancellationTokenSource lifetime = new();
    private readonly Task worker;
    private readonly Queue<long> updates = new();
    private readonly Channel<JoinReply> replies = Channel.CreateBounded<JoinReply>(4);
    private DiscordNotice? notice;
    private volatile string offered = "";
    private DiscordActivity? latest;
    internal volatile Connection Status;

    internal DiscordClient(string id, string prefix = "discord-ipc-")
    {
        worker = Task.Run(() => Run(id, prefix, lifetime.Token));
    }

    internal void Publish(DiscordActivity activity)
    {
        offered = activity.secrets?.join ?? "";
        changes.Writer.TryWrite(activity);
    }

    internal bool HasNotice => Volatile.Read(ref notice) != null;
    internal DiscordNotice? TakeNotice() => Interlocked.Exchange(ref notice, null);
    internal bool Respond(JoinReply reply) => Status == Connection.Connected && offered != "" &&
        offered == reply.Secret && replies.Writer.TryWrite(reply);

    internal async Task Stop()
    {
        await lifetime.CancelAsync().ConfigureAwait(false);
        await worker.ConfigureAwait(false);
        lifetime.Dispose();
    }

    private async Task Run(string id, string prefix, CancellationToken token)
    {
        try
        {
            await changes.Reader.WaitToReadAsync(token);
            while (!token.IsCancellationRequested)
            {
                Status = Connection.Waiting;
                for (int i = 0; i < 10; i++)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        using var pipe = new DiscordPipe(prefix + i, (root, evt) =>
                        {
                            if (DiscordNotice.Parse(root, evt, offered) is { } item)
                                Interlocked.Exchange(ref notice, item);
                        });
                        await pipe.Open(id, token);
                        await Serve(pipe, token);
                    }
                    catch (InvalidDataException) { Status = Connection.Rejected; break; }
                    catch (Exception) when (!token.IsCancellationRequested)
                    {
                        if (Status == Connection.Connected) { Status = Connection.Waiting; break; }
                    }
                }
                await Task.Delay(Status == Connection.Rejected ? 30000 : 5000, token);
            }
        }
        catch (Exception) when (token.IsCancellationRequested) { }
    }

    private async Task Serve(DiscordPipe pipe, CancellationToken token)
    {
        using var session = CancellationTokenSource.CreateLinkedTokenSource(token);
        // Keep the in-flight read alive until Discord has acknowledged a final clear.
        using var reader = new CancellationTokenSource();
        var read = pipe.Read(reader.Token);
        var respond = replies.Reader.WaitToReadAsync(session.Token).AsTask();
        DiscordActivity? sent = null;
        async Task WaitWhileReading(Task wait)
        {
            while (!wait.IsCompleted)
            {
                var task = await Task.WhenAny(wait, read, respond);
                if (task == wait) break;
                if (task == respond)
                {
                    while (replies.Reader.TryRead(out var reply))
                        if (reply.Secret == offered && sent?.secrets?.join == offered)
                            await pipe.Respond(reply, token);
                    respond = replies.Reader.WaitToReadAsync(session.Token).AsTask();
                    continue;
                }
                await pipe.Accept(await read, "", token);
                read = pipe.Read(reader.Token);
            }
            await wait;
        }
        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (sent != null) await WaitWhileReading(changes.Reader.WaitToReadAsync(session.Token).AsTask());
                // Coalesce browsing and seeks. Never leave an old invitation up during the rate-limit wait.
                long delay = updates.Count < 5 ? 0 : updates.Peek() + 20000 - Environment.TickCount64;
                using (var window = CancellationTokenSource.CreateLinkedTokenSource(session.Token))
                {
                    window.CancelAfter((int)Math.Max(500, delay));
                    while (true)
                    {
                        while (changes.Reader.TryRead(out var next)) latest = next;
                        if (sent?.secrets != null && sent.secrets != latest?.secrets) break;
                        if (window.IsCancellationRequested) break;
                        try { await WaitWhileReading(changes.Reader.WaitToReadAsync(window.Token).AsTask()); }
                        catch (OperationCanceledException) when (window.IsCancellationRequested) { break; }
                    }
                }
                token.ThrowIfCancellationRequested();
                if (latest == null || latest == sent) continue;
                if (updates.Count == 5) updates.Dequeue();
                updates.Enqueue(Environment.TickCount64);
                string nonce = Guid.NewGuid().ToString("N");
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(5000);
                sent = latest;
                await pipe.Set(sent, nonce, timeout.Token);
                bool accepted;
                do
                {
                    accepted = await pipe.Accept(await read.WaitAsync(timeout.Token), nonce, timeout.Token);
                    read = pipe.Read(reader.Token);
                } while (!accepted);
                Status = Connection.Connected;
            }
        }
        finally
        {
            session.Cancel();
            while (replies.Reader.TryRead(out _)) { }
            Interlocked.Exchange(ref notice, null);
            try
            {
                if (sent != null && token.IsCancellationRequested)
                {
                    using var timeout = new CancellationTokenSource(200);
                    string nonce = Guid.NewGuid().ToString("N");
                    await pipe.Set(null, nonce, timeout.Token);
                    while (!await pipe.Accept(await read.WaitAsync(timeout.Token), nonce, timeout.Token))
                        read = pipe.Read(reader.Token);
                }
            }
            finally { reader.Cancel(); }
        }
    }
}
