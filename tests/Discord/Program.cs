using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Discord;

static void Check(bool pass, string label)
{
    if (!pass) throw new Exception(label);
}

var chart = new PlayChart(4, [new(0, 100, 100), new(1, 1600, 1600)]);
await using var audio = new AudioSession(new PreviewAudio());
var session = new PlaySession(chart, audio, new("PRIVATE_TRACK", 0, "", 48000, 0));
await session.StartAsync(false, default);
RoundPresence snapshot;
using (var driver = new RoundDriver(session, null, []))
{
    snapshot = RoundPresence.Capture(session, driver.Frame, "Song", "Artist", "Hard", "4K", false, false);
    Check(snapshot.Mode == PlayMode.Play && !JsonSerializer.Serialize(snapshot).Contains("PRIVATE_TRACK"), "snapshot");
}
await session.StopAsync();
var art = new Artwork("heartbeat", "YOKKO");
var sample = snapshot with { PositionMs = 25000, StartMs = 10000, EndMs = 100000, Rate = 1.5,
    Mods = "DT", Accuracy = .9876, Combo = 123 };
DiscordActivity Format(RoundPresence r) => DiscordActivity.Round(r, "Playing", "", 1000000, art);
var playing = Format(sample);
Check(playing.timestamps == new Timestamps(990, 1050) && playing.state == "Playing · 4K · 1.5× · +DT · 98.76% · 123x · Hard", "rate");
Check(Format(sample with { Paused = true }).timestamps == null &&
      Format(sample with { Results = true }).timestamps == null &&
      Format(sample with { DynamicRate = true }).timestamps == null, "no stale countdown");
Check(Format(sample with { Mode = PlayMode.Auto }).state?.Contains('%') == false, "autoplay");
var longTitle = Format(sample with { Title = string.Concat(Enumerable.Repeat("猫🎵", 80)), Artist = "" });
Check(Encoding.UTF8.GetByteCount(longTitle.details) <= 128 && !longTitle.details.Contains('�'), "unicode");
Check(DiscordActivity.Menu("Menu", 123, art, @"C:\private\file").details == "Menu", "path");

var meta = new ChartMetadata(ChartFormat.OsuMania, "Title", "Artist", "Author", "Test", 4,
    10, 1, 120, 10000, null, null, null, null, BeatmapId: 123, BeatmapSetId: 456);
var link = playing.Link(DiscordChart.From(meta));
Check(link.buttons?.Length == 2 && link.details_url == "https://osu.ppy.sh/beatmapsets/456#mania/123" &&
    link.assets?.small_image == "heartbeat", "osu! links");
Check(DiscordChart.From(meta with { Format = ChartFormat.Quaver })?.Page == "https://quavergame.com/mapsets/456/maps/123"
    && DiscordChart.From(meta with { BeatmapSetId = -1 }) == null, "catalog links");
var invite = new DiscordInvite("0123456789ABCDEF", "AFFE1234", new string('A', 64) + "-0");
var live = new DiscordInvite(invite.Scope, "0123456789AB", "");
var shared = playing.Share(new("ephemeral", 3), invite);
Check(shared.buttons == null && shared.secrets?.join == invite.Secret && shared.party?.size?[0] == 3 &&
    !shared.details.Contains(invite.Code) && !shared.state!.Contains(invite.Code), "private join data");
Check(playing.Share(new("watch", 0), live).secrets?.spectate == live.Secret &&
    DiscordInvite.Parse(invite.Secret, true) == null && DiscordInvite.Parse(live.Secret, false) == null &&
    DiscordInvite.Parse("Y1:https://invalid:AFFE1234:chart", false) == null &&
    DiscordInvite.Parse(invite.Secret + "/command", false) == null, "invite validation");

using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
var token = deadline.Token;
string prefix = $"yokko-test-{Guid.NewGuid():N}-";
using var server = new NamedPipeServerStream(prefix + 1, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
    PipeOptions.Asynchronous, 16384, 16384);
async Task<JsonElement> Read(int op)
{
    byte[] header = new byte[8];
    await server.ReadExactlyAsync(header, token);
    Check(BitConverter.ToInt32(header) == op, $"opcode {op}");
    byte[] body = new byte[BitConverter.ToInt32(header, 4)];
    await server.ReadExactlyAsync(body, token);
    return JsonSerializer.Deserialize<JsonElement>(body);
}
async Task Write(int op, object data)
{
    var body = JsonSerializer.SerializeToUtf8Bytes(data);
    await server.WriteAsync(BitConverter.GetBytes(op), token);
    await server.WriteAsync(BitConverter.GetBytes(body.Length), token);
    await server.WriteAsync(body, token);
}
async Task Ready()
{
    await server.WaitForConnectionAsync(token);
    var handshake = await Read(0);
    Check(handshake.GetProperty("client_id").GetString() == "123" && handshake.GetProperty("v").GetInt32() == 1, "handshake");
    await Write(1, new { evt = "READY" });
    foreach (var evt in new[] { "ACTIVITY_JOIN", "ACTIVITY_SPECTATE", "ACTIVITY_JOIN_REQUEST" })
    {
        var sub = await Read(1);
        Check(sub.GetProperty("cmd").GetString() == "SUBSCRIBE" && sub.GetProperty("evt").GetString() == evt, "subscribe");
        await Write(1, new { cmd = "SUBSCRIBE", nonce = sub.GetProperty("nonce").GetString(), data = new { evt } });
    }
    await Write(3, new { ping = 42 });
    Check((await Read(4)).GetProperty("ping").GetInt32() == 42, "pong");
}
async Task Accept()
{
    var cmd = await Read(1);
    Check(cmd.GetProperty("cmd").GetString() == "SET_ACTIVITY", "set");
    var args = cmd.GetProperty("args");
    var activity = args.GetProperty("activity");
    Check(args.GetProperty("pid").GetInt32() == Environment.ProcessId &&
        activity.GetProperty("details").GetString() == playing.details &&
        activity.GetProperty("assets").GetProperty("large_image").GetString() == "heartbeat", "latest");
    await Write(1, new { nonce = cmd.GetProperty("nonce").GetString(), cmd = "SET_ACTIVITY" });
}
var client = new DiscordClient("123", prefix);
async Task<DiscordNotice> Receive()
{
    while (true)
    {
        if (client.TakeNotice() is { } notice) return notice;
        await Task.Delay(10, token);
    }
}
client.Publish(longTitle);
await Ready();
client.Publish(playing);
await Accept();
while (client.Status != Connection.Connected) await Task.Delay(10, token);
await Write(1, new { cmd = "DISPATCH", evt = "ACTIVITY_JOIN", data = new { secret = invite.Secret } });
Check((await Receive()).Invite == invite, "join event");
await Write(1, new { cmd = "DISPATCH", evt = "ACTIVITY_SPECTATE", data = new { secret = live.Secret } });
Check((await Receive()).Invite == live, "watch event");
client.Publish(shared);
await Accept();
foreach (bool confirm in new[] { false, true })
{
    await Write(1, new { cmd = "DISPATCH", evt = "ACTIVITY_JOIN_REQUEST", data = new { user = new { id = "12345", username = "Guest" } } });
    var item = await Receive();
    Check(item.User == "12345" && item.Offered == invite.Secret && item.Name == "Guest", "join request");
    Check(client.Respond(new(item.User, confirm, item.Offered)), "manual reply");
    var response = await Read(1);
    Check(response.GetProperty("cmd").GetString() == (confirm ? "SEND_ACTIVITY_JOIN_INVITE" : "CLOSE_ACTIVITY_REQUEST") &&
        response.GetProperty("args").GetProperty("user_id").GetString() == item.User, "reply");
}
client.Publish(playing);
Check(!client.Respond(new("12345", true, invite.Secret)), "reject stale request");
await Accept();
server.Disconnect();
await Ready();
await Accept();
while (client.Status != Connection.Connected) await Task.Delay(10, token);
client.Publish(playing);
await Task.Delay(550, token);
var stopped = client.Stop();
var clear = await Read(1);
Check(clear.GetProperty("args").GetProperty("activity").ValueKind == JsonValueKind.Null, "clear");
await Write(1, new { nonce = clear.GetProperty("nonce").GetString(), cmd = "SET_ACTIVITY" });
await stopped.WaitAsync(token);
Console.WriteLine("Discord links, invites, join requests, timing, UTF-8, IPC, reconnect, deduplication and clear passed.");
