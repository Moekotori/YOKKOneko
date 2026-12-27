using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;
using YokkoNeko.Broadcast;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Broadcast;
using YokkoNeko.Runtime.Play;

static void Expect(bool pass, string label)
{
    if (!pass) throw new Exception("Broadcast: " + label);
}

var backend = new PreviewAudio();
await using var audio = new AudioSession(backend);
var chart = new PlayChart(4, [new(0, 100, 100), new(2, 200, 500), new(1, 600, 600), new(3, 1600, 1600)]);
var play = new PlaySession(chart, audio, new("PRIVATE_TRACK", 0, "", 48000, 0),
    plan: new RoundPlan { PersonalTarget = .965 }, profile: JudgementProfile.Preset(JudgeStyle.OsuLazer));
play.PrepareCurve(null, null, default);
await play.StartAsync(false, default);
using var driver = new RoundDriver(play, null, []);
long Stamp(int ms) => (long)Math.Round((ms - backend.PlaybackTimeMilliseconds) * Stopwatch.Frequency / 1000);
driver.Input(new(Stamp(85), 0, true));
driver.Input(new(Stamp(110), 0, false));
driver.Input(new(Stamp(210), 2, true));
driver.Update(Stamp(250));

var temporary = new TcpListener(IPAddress.Loopback, 0);
temporary.Start();
int port = ((IPEndPoint)temporary.LocalEndpoint).Port;
temporary.Stop();
if (args is ["--preview", var fixedPort]) port = int.Parse(fixedPort);
var feed = new LiveFeed();
using var server = new LoopbackServer(feed, port);
var song = new LiveSong("Blue Signal <b>test</b>", "YOKKO Neko", "Pulse", "", "osu!mania");
if (args is ["--preview"] or ["--preview", _])
{
    Console.WriteLine(server.Url);
    feed.Begin(song);
    while (Console.ReadLine() is string line && line != "quit")
    {
        if (line is "idle" or "loading") feed.Publish(line);
        if (line is "playing" or "paused" or "results") feed.Publish(line, driver.Frame);
        Console.WriteLine(feed.Read().State ?? "idle");
    }
    return;
}

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
var token = timeout.Token;
var samples = new LiveFeed();
samples.Begin(song);
for (int i = 0; i < 32; i++) samples.Publish("playing", driver.Frame);
long before = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 256; i++) samples.Publish("playing", driver.Frame);
long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
Expect(allocated == 0 && samples.Read().Sequence == 288, "no publisher allocation, latest frame only");
using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(server.Url) };
var ws = $"ws://127.0.0.1:{port}/ws/v1";
const string api = "api/v1/state";
async Task<JsonElement> State(string path = api)
{
    string body = await http.GetStringAsync(path, token);
    using var doc = JsonDocument.Parse(body);
    return doc.RootElement.Clone();
}
async Task<JsonElement> Next(ClientWebSocket socket)
{
    var bytes = new byte[32768];
    int n = 0;
    ValueWebSocketReceiveResult read;
    do
    {
        read = await socket.ReceiveAsync(bytes.AsMemory(n), token);
        Expect(read.MessageType == WebSocketMessageType.Text, "text feed");
        n += read.Count;
    } while (!read.EndOfMessage);
    using var doc = JsonDocument.Parse(bytes.AsMemory(0, n));
    return doc.RootElement.Clone();
}

try
{
    using var conflict = new LoopbackServer(feed, port);
    throw new Exception("Conflicting port accepted");
}
catch (HttpListenerException) { }
Expect((await State()).GetProperty("state").GetString() == "idle", "idle");
foreach (string file in new[] { "", "overlay", "overlay.css", "studio.css", "layout.js", "overlay.js",
    "studio.js", "language.js", "sample.js", "wordmark.svg", "outfit.ttf", "outfit-OFL.txt", "seaside.png" })
{
    using var response = await http.GetAsync(file, HttpCompletionOption.ResponseHeadersRead, token);
    Expect(response.IsSuccessStatusCode && response.Content.Headers.ContentLength > 0, "embedded " + file);
}
foreach (string q in new[] { "?hz=61", "?hz=0", "?fields=unknown", "?fields=" })
    Expect((await http.GetAsync(api + q, token)).StatusCode == HttpStatusCode.BadRequest, "invalid query");
Expect((await http.GetAsync("app.cfg", token)).StatusCode == HttpStatusCode.NotFound, "allowlist");
Expect((await http.PostAsync(api, null, token)).StatusCode == HttpStatusCode.MethodNotAllowed, "no commands");
using var remote = new HttpRequestMessage(HttpMethod.Get, api);
remote.Headers.Add("Origin", "https://example.invalid");
Expect((await http.SendAsync(remote, token)).StatusCode == HttpStatusCode.Forbidden, "foreign page");
using var foreign = new ClientWebSocket();
foreign.Options.SetRequestHeader("Origin", "https://example.invalid");
try
{
    await foreign.ConnectAsync(new Uri(ws), token);
    throw new Exception("Foreign WebSocket origin accepted");
}
catch (WebSocketException) { }

using var client = new ClientWebSocket();
client.Options.SetRequestHeader("Origin", server.Url.TrimEnd('/'));
await client.ConnectAsync(new Uri(ws + "?fields=keys,timing&hz=60"), token);
Expect((await Next(client)).GetProperty("state").GetString() == "idle", "first websocket state");
feed.Begin(song);
feed.Publish("playing", driver.Frame);
var live = await Next(client);
Expect(live.GetProperty("state").GetString() == "playing" && !live.TryGetProperty("song", out _) &&
    !live.TryGetProperty("training", out _), "socket selection");
Expect(live.GetProperty("keys").GetProperty("kps").GetInt32() == 2 &&
    live.GetProperty("keys").GetProperty("edges")[2].GetProperty("id").GetInt32() == 3 &&
    live.GetProperty("timing").GetProperty("samples").GetInt32() == 2, "playing keys and timing");
var all = await State();
Expect(all.GetProperty("version").GetInt32() == 1 && all.GetProperty("song").GetProperty("title").GetString() == song.Title &&
    all.GetProperty("training").GetProperty("target").GetDouble() == 96.5 &&
    all.GetProperty("curve").GetProperty("values").GetArrayLength() == 112 &&
    !all.GetRawText().Contains("PRIVATE_TRACK"), "full public snapshot");
Expect(!(await State(api + "?fields=play")).TryGetProperty("song", out _), "HTTP selection");
foreach (string transition in new[] { "paused", "results", "idle" })
{
    feed.Publish(transition, transition == "idle" ? null : driver.Frame);
    var current = await Next(client);
    Expect(current.GetProperty("state").GetString() == transition &&
        current.TryGetProperty("keys", out _) == (transition != "idle"), "transition " + transition);
}
await client.SendAsync("no"u8.ToArray(), WebSocketMessageType.Text, true, token);
var closed = await client.ReceiveAsync(new ArraySegment<byte>(new byte[64]), token);
Expect(closed.CloseStatus == WebSocketCloseStatus.PolicyViolation, "read-only websocket");
using var second = new ClientWebSocket();
await second.ConnectAsync(new Uri(ws), token);
_ = await Next(second);
var peers = new List<ClientWebSocket>();
try
{
    for (int i = 0; i < 7; i++)
    {
        var peer = new ClientWebSocket();
        peers.Add(peer);
        await peer.ConnectAsync(new Uri(ws + "?hz=1"), token);
        _ = await Next(peer);
    }
    using var extra = new ClientWebSocket();
    try
    {
        await extra.ConnectAsync(new Uri(ws), token);
        throw new Exception("WebSocket limit exceeded");
    }
    catch (WebSocketException) { }
    Expect((await State()).GetProperty("state").GetString() == "idle", "HTTP available at socket limit");
    server.Dispose();
    await server.Completion.WaitAsync(token);
}
finally { foreach (var peer in peers) peer.Dispose(); }
using var again = new LoopbackServer(feed, port);
Expect((await State()).GetProperty("state").GetString() == "idle", "port released and rebound");
Console.WriteLine("Broadcast HTTP, WebSocket and shutdown checks passed");
