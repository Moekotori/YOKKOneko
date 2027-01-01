using System.Security.Cryptography;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Online;
using YokkoNeko.Runtime.Online;

static void Check(bool pass, string label)
{
    if (!pass) throw new Exception("online: " + label);
}
static async Task Reject(Func<Task> operation, string reason)
{
    try { await operation(); throw new Exception("Expected " + reason); }
    catch (OnlineException e) when (e.Message == reason) { }
}
var root = Directory.CreateTempSubdirectory("neko-online-");
var clock = new ManualClock();
string charts = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../game/assets/audio"));
string fixtures = root.CreateSubdirectory("charts").FullName;
foreach (string path in Directory.EnumerateFiles(charts, "*.osu"))
    File.Copy(path, Path.Combine(fixtures, Path.GetFileName(path)));
string svPath = Path.Combine(fixtures, "practice.osu");
File.WriteAllText(svPath, File.ReadAllText(Path.Combine(charts, "blue_signal_4k.osu"))
    .Replace("[HitObjects]", "400,-50,4,1,0,80,0,0\n\n[HitObjects]"));
var scratch = MatchChecks.Install(fixtures);
var server = YokkoNeko.Server.Program.Build(["--urls","http://127.0.0.1:0", "--database",
    Path.Combine(root.FullName,"test.db"), "--charts", fixtures, "--Logging:LogLevel:Default","Warning"], clock);
try
{
    await server.StartAsync();
    var url = server.Urls.Single();
    if (args is ["--godot", var engine])
    {
        var app = new System.Diagnostics.ProcessStartInfo(Path.GetFullPath(engine))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            ArgumentList = { "--headless", "--audio-driver", "Dummy", "--path", Path.GetFullPath(Path.Combine(charts, "../..")),
                "--quit-after", "600", "--script", "../tests/Online/lobby.gd", "--", url }
        };
        app.Environment["APPDATA"] = root.FullName;
        app.Environment["LOCALAPPDATA"] = root.FullName;
        using var child = System.Diagnostics.Process.Start(app)!;
        var output = child.StandardOutput.ReadToEndAsync();
        var error = child.StandardError.ReadToEndAsync();
        await child.WaitForExitAsync();
        Console.WriteLine(await output);
        Console.Error.WriteLine(await error);
        Check(child.ExitCode == 0 && (await output).Contains("Online scene checks: 0 errors") &&
            !(await error).Contains("ERROR:"), "Godot lobby");
    }
    using var one = new OnlineClient(url);
    using var two = new OnlineClient(url);
    using var guest = new OnlineClient(url);
    byte[] bytes = File.ReadAllBytes(Path.Combine(charts,"blue_signal_4k.osu"));
    var chart = ChartReader.ReadMania(bytes);
    var setup = new MatchRules(Convert.ToHexString(MD5.HashData(bytes)) + "-0",
        ManiaModConfigurationCodec.Capture(ManiaModSet.Empty),JudgementProfile.Default);
    var trace = ManiaBeatmapModTransformer.AutoInputs(chart, ManiaModSet.Empty, JudgementProfile.Default);
    var acc = new Credentials("TestA", Guid.NewGuid().ToString("N"));
    await Reject(() => guest.ReadBoard(setup,default), "expired");
    await one.Login(acc, true, default);
    await two.Login(acc with { Name = "TestB" }, true, default);
    await Reject(() => guest.Login(acc with { Password = "wrong-test-password" }, false, default), "invalid");
    await Reject(() => guest.Login(acc, true, default), "name_taken");
    Check((await one.ReadBoard(setup,default)).Rows.Length == 0,"fresh board");
    var sv = setup with { Chart = Convert.ToHexString(MD5.HashData(File.ReadAllBytes(svPath))) + "-0" };
    var nsv = sv with { Mods = ManiaModConfigurationCodec.Capture(new([ManiaModId.ConstantSpeed])) };
    await Reject(() => one.Submit(new(nsv, trace), default), "rules");
    Check((await one.ReadBoard(sv, default)).Rows.Length == 0, "NSV never enters standings");
    await MatchChecks.Run(one, two, setup, scratch, () => clock.Advance(TimeSpan.FromMinutes(1)));
    await one.UpdateRoom("create", setup, default);
    string code = one.Room!.Code;
    var different = setup with { Mods = ManiaModConfigurationCodec.Capture(new ManiaModSet([ManiaModId.Mirror])) };
    await Reject(() => two.UpdateRoom("join", different, default, code), "mismatch");
    await two.UpdateRoom("join", setup, default, code);
    await two.UpdateRoom("enqueue", different, default);
    await Reject(() => two.UpdateRoom("next", null, default), "locked");
    await one.UpdateRoom("ready", setup, default);
    await two.UpdateRoom("ready", setup, default);
    await one.UpdateRoom("poll", null, default);
    Check(one.Room?.Players.Length == 2 && one.Room.StartUtc == two.Room!.StartUtc &&
        one.StartsIn is > 7000 and <= 7500, "shared countdown");
    await Reject(() => one.Submit(new(setup, trace, code, 1), default), "locked");
    clock.Advance(TimeSpan.FromMinutes(1));
    await Reject(() => one.Submit(new(setup, [new(44, 7, true)]),default), "trace");
    var best = await one.Submit(new(setup,trace,code,1),default);
    Check(best.Result is { Accuracy: 1, Score: 1000000 }, "referee");
    await two.Submit(new(setup,trace.Skip(2).ToArray(),code,1),default);
    await one.UpdateRoom("poll", null, default);
    Check(one.Room!.Players.All(p => p.Result != null),"both scores");
    var ranked = await one.Submit(new(setup,trace.Skip(2).ToArray()),default);
    Check(ranked.Rows.Length == 2 && ranked.Rows.First() == best.Result,"best retained");
    Check((await one.ReadBoard(different,default)).Rows.Length == 0, "separate rule boards");
    await one.UpdateRoom("reset",setup,default);
    Check(one.Room is { Queue.Length: 1, History.Length: 1 }, "queue persists and history advances");
    await one.UpdateRoom("next",null,default);
    Check(one.Room is { Queue.Length: 0, History.Length: 1 }, "host advances");
    await Reject(() => two.UpdateRoom("ready", setup, default), "mismatch");
    await CommunityChecks.Run(one, two, setup, trace, fixtures);
    var lastFeed = await one.Live(new("open"), default);
    await one.Logout(default);
    await Reject(() => two.Live(new("watch", lastFeed.Code), default), "no_room");
    await two.UpdateRoom("poll",null,default);
    Check(two.Room!.Host == two.Player && two.Room.Players.Length == 1,"host transfer");
    await guest.Login(acc,false,default);
    Check((await guest.ReadBoard(setup,default)).Rows.Length == 2, "account relogin");
    clock.Advance(TimeSpan.FromHours(13));
    await Reject(() => guest.ReadBoard(setup,default), "expired");
    Console.WriteLine("Loopback accounts, two-player start, replay verification, standings, rematch and expiry passed");
}
finally
{
    await server.StopAsync();
    await server.DisposeAsync();
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    root.Delete(true);
}
sealed class ManualClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan by) => now += by;
}
