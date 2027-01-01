using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Server;

public static class Program
{
    public static async Task Main(string[] args)
    {
        if (args is not ["--check"])
        {
            await Build(args).RunAsync();
            return;
        }
        // Exercise a published package without opening the player's database or a public port.
        await using var app = Build(["--urls", "http://127.0.0.1:0", "--database", ":memory:",
            "--Logging:LogLevel:Default", "Warning"]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await app.StartAsync(timeout.Token);
        try
        {
            using var client = new HttpClient(new HttpClientHandler { UseProxy = false });
            var health = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(
                app.Urls.Single() + "/health", timeout.Token);
            Console.WriteLine(health);
            if (health.GetProperty("charts").GetInt32() == 0)
                throw new InvalidDataException("No playable charts in the packaged catalog.");
        }
        finally { await app.StopAsync(); }
    }

    public static WebApplication Build(string[] args, TimeProvider? clock = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        string? url = builder.Configuration["urls"];
        if (string.IsNullOrEmpty(url)) builder.WebHost.UseUrls("http://127.0.0.1:5089");
        builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 16 * 1024 * 1024);
        builder.Services.AddRateLimiter(limits =>
        {
            limits.RejectionStatusCode = 429;
            static string Ip(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "";
            limits.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(Ip(context), _ => new FixedWindowRateLimiterOptions
                    { PermitLimit = 280, Window = TimeSpan.FromMinutes(1) }));
            limits.AddPolicy("entry", context => RateLimitPartition.GetFixedWindowLimiter(Ip(context),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
            limits.AddConcurrencyLimiter("score", options => options.PermitLimit = 4);
        });
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.MaxDepth = 16);
        var app = builder.Build();
        var time = clock ?? TimeProvider.System;
        var db = new ScoreDatabase(builder.Configuration["database"] ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YokkoNeko", "Server", "neko.db"));
        var referee = new ChartReferee(builder.Configuration["charts"] ?? Path.Combine(AppContext.BaseDirectory, "charts"));
        var accounts = new Accounts(db, time);
        var rooms = new Rooms(time);
        var events = new Events(db, referee, time);
        var streams = new Spectators(time);

        app.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!context.Request.IsHttps && (context.Connection.RemoteIpAddress == null ||
                !IPAddress.IsLoopback(context.Connection.RemoteIpAddress)))
            {
                context.Response.StatusCode = 403;
                return;
            }
            try { await next(); }
            catch (Rejected ex)
            {
                context.Response.StatusCode = ex.Status;
                await context.Response.WriteAsJsonAsync(new Problem(ex.Message));
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or NotSupportedException or OverflowException)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsJsonAsync(new Problem("bad_request"));
            }
        });
        app.UseRateLimiter();
        app.MapGet("/health", () => new { version = 1, charts = referee.Count });
        var api = app.MapGroup("/v1");
        api.MapPost("/register", (Credentials body) => accounts.Enter(body, true)).RequireRateLimiting("entry");
        api.MapPost("/login", (Credentials body) => accounts.Enter(body, false)).RequireRateLimiting("entry");
        api.MapPost("/logout", (HttpContext ctx) =>
        {
            string player = accounts.Require(ctx, true);
            rooms.Leave(player);
            streams.Stop(player);
            return Results.Ok();
        });
        var signed = api.MapGroup("");
        app.Use(async (ctx, next) =>
        {
            if (ctx.GetEndpoint()?.Metadata.GetMetadata<Signed>() != null)
                ctx.Items["player"] = accounts.Require(ctx);
            await next();
        });
        signed.WithMetadata(new Signed());
        signed.MapPost("/board", (MatchRules rules) =>
        {
            var contest = referee.Resolve(rules);
            return new Board(contest.Title, contest.Label, db.Ranking(contest.BoardKey));
        });
        signed.MapPost("/submit", (HttpContext context, Submission play, CancellationToken token) =>
        {
            string name = (string)context.Items["player"]!;
            var contest = referee.Resolve(play.Rules);
            var result = ChartReferee.Verify(name, contest, play.Inputs, token);
            rooms.Finish(name, contest, play, result);
            return new Board(contest.Title, contest.Label, db.Ranking(contest.BoardKey, result), result);
        }).RequireRateLimiting("score");
        signed.MapPost("/live", (HttpContext ctx, LiveRequest request) =>
            streams.Handle((string)ctx.Items["player"]!, request));
        signed.MapPost("/events", (HttpContext ctx, EventRequest request, CancellationToken token) =>
            events.Handle((string)ctx.Items["player"]!, request, token)).RequireRateLimiting("score");
        signed.MapPost("/room", (HttpContext context, RoomCommand body) =>
        {
            var contest = body.Action is "create" or "join" or "ready" or "unready" or "enqueue" ? referee.Resolve(body.Rules) : null;
            return Results.Json(new { lobby = rooms.Update((string)context.Items["player"]!, body, contest) });
        });
        return app;
    }
    private sealed class Signed;
}
