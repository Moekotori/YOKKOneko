using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Online;

public sealed class OnlineException(string code) : Exception(code);

public sealed class OnlineClient : IDisposable
{
    private readonly HttpClient http;
    private Ticket? login;
    public string Player => login?.Name ?? "";
    // Match invitations against an already configured service without sharing its address.
    public string ServiceTag { get; }
    public Lobby? Room { get; private set; }
    private long start;
    public int StartsIn => Room is { StartUtc: > 0 }
        ? (int)Math.Clamp(Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), start).TotalMilliseconds, int.MinValue, int.MaxValue)
        : -1;

    public OnlineClient(string address)
    {
        if (!Uri.TryCreate(address.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == "http" && uri.IsLoopback)) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new OnlineException("address");
        var service = new Uri(uri, "v1/");
        ServiceTag = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(service.AbsoluteUri)).AsSpan(0, 8));
        http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = service, Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144
        };
    }

    public async Task Login(Credentials credentials, bool create, CancellationToken token)
    {
        login = await Post<Ticket>(create ? "register" : "login", credentials, token).ConfigureAwait(false);
        Room = null;
    }

    public Task<LiveReply> Live(LiveRequest request, CancellationToken token) => Post<LiveReply>("live", request, token);
    public Task<EventPage> Events(EventRequest request, CancellationToken token) => Post<EventPage>("events", request, token);
    public Task<Board> ReadBoard(MatchRules rules, CancellationToken token) => Post<Board>("board", rules, token);
    public Task<Board> Submit(Submission play, CancellationToken token) => Post<Board>("submit", play, token);
    public async Task UpdateRoom(string action, MatchRules? rules, CancellationToken token, string? code = null)
    {
        long before = Stopwatch.GetTimestamp();
        try
        {
            var response = await Post<RoomResponse>("room", new RoomCommand(action, code ?? Room?.Code ?? "", rules), token)
                .ConfigureAwait(false);
            Room = response.Lobby;
            if (Room is { StartUtc: > 0 } room)
            {
                long now = Stopwatch.GetTimestamp();
                start = now - (now - before) / 2 + (long)(Math.Clamp(room.StartUtc - room.ServerUtc, -3600000, 30000)
                    * (Stopwatch.Frequency / 1000d));
            }
        }
        catch (OnlineException e) when (e.Message == "no_room")
        {
            Room = null;
            throw;
        }
    }

    public async Task Logout(CancellationToken token)
    {
        try { if (login != null) await Post<object>("logout", new { }, token).ConfigureAwait(false); }
        finally { login = null; Room = null; }
    }

    private async Task<T> Post<T>(string route, object payload, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(payload, payload.GetType()) };
        if (login != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        using var response = await http.SendAsync(request, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            if ((int)response.StatusCode == 401) { login = null; Room = null; }
            string code = (int)response.StatusCode == 429 ? "busy" : "server";
            try
            {
                if (await response.Content.ReadFromJsonAsync<Problem>(token).ConfigureAwait(false)
                    is { Code.Length: > 0 and < 40 } problem && problem.Code.All(c => char.IsAsciiLetter(c) || c == '_'))
                    code = problem.Code;
            }
            catch (JsonException) { }
            throw new OnlineException(code);
        }
        if (route == "logout") return default!;
        return await response.Content.ReadFromJsonAsync<T>(token).ConfigureAwait(false) ?? throw new OnlineException("server");
    }

    public void Dispose() => http.Dispose();
}
