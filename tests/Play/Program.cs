using System.IO.Compression;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

static void Check(bool pass, string label)
{
    if (!pass) throw new Exception(label);
}

if (args is [] or ["--patterns"] or ["--patterns", "--native"]) PatternChecks.Run(args.Length == 2);
if (args is ["--patterns", ..]) return;
if (args is [] or ["--stars"]) await StarChecks.Run();
if (args is ["--stars"]) return;
if (args is ["--mods"])
{
    await ModChecks.Run();
    return;
}
if (args is [] or ["--bms"]) await BmsChecks.Run();
if (args is [] or ["--bms"]) await BmsonChecks.Run();
if (args is ["--bms"]) return;
if (args is ["--storyboard", ..])
{
    await StoryboardChecks.Run(args[1..]);
    return;
}
if (args is ["--replay", ..])
{
    await ReplayChecks.Run(args[1..]);
    return;
}
if (args is [] or ["--editor"]) await DraftChecks.Run();
if (args is ["--editor"]) return;
if (args is [] or ["--studio"]) await StudioChecks.Run();
if (args is ["--studio"]) return;
if (args is [] or ["--input"]) await InputChecks.Run();
if (args is ["--input"]) return;
await JudgementChecks.Run();
if (args is ["--judgement"]) return;
await SelectionChecks.Run();
if (args is ["--selection"]) return;
await ModChecks.Run();
await ReplayChecks.Run([]);
await FormatChecks.Run();
await QuaverScrollChecks.Run();
await OsuScrollChecks.Run();
await StoryboardChecks.Run([]);

var scroll = new ManiaScroll(33);
Check(Math.Abs(scroll.TimeMs - 11485d / 33) < 0.0001, "mania reference scroll time");
Check(Math.Abs(scroll.PixelsPerMs(480) * scroll.TimeMs - 402) < 0.001, "legacy hit position");
Check(new ManiaScroll(0).Speed == 1 && new ManiaScroll(41).Speed == 40 &&
    new ManiaScroll(29.58).Speed == 29.58 && new ManiaScroll(double.NaN).Speed == 8, "mania range");
Check(scroll.Display(true) == 1083 && scroll.Display(false) == 33, "switching units leaves the speed intact");
var c600 = ManiaScroll.FromDisplay(600, true);
Check(Math.Abs(c600.PixelsPerMs(480) - 0.64) < 1e-6, "C600 at 100% zoom");
Check(ManiaScroll.FromDisplay(33.01, false).Display(false) == 33.01, "fine mania step");
for (int c = 33; c <= 1313; c++)
{
    var converted = ManiaScroll.FromDisplay(c, true);
    Check(converted.Speed is >= 1 and <= 40 && new ManiaScroll(converted.Speed).Display(true) == c,
        "CMod step and persisted speed");
}

var demo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../game/assets/audio"));
var scan = await ChartScanner.ScanAsync(demo);
Check(scan.Charts.Count(PlayFiles.Supported) == 4, "four built-in difficulties");
foreach (var item in scan.Charts.Where(PlayFiles.Supported))
{
    using var files = PlayFiles.Open(item, default);
    using var stable = PlayFiles.Open(item with { Sha256 = null }, default);
    Check(stable.Chart.Count == files.Chart.Count, "stable database identity");
    var chart = files.Chart;
    Check(chart.Count == item.Metadata.NoteCount && chart.EndMs == item.Metadata.EndTimeMs, "summary parity");
    var inputs = Enumerable.Range(0, chart.Keys).SelectMany(lane => chart.Lane(lane).ToArray())
        .SelectMany(n => new PlayInput[] { new(n.StartMs, n.Lane, true), new(n.EndMs, n.Lane, false) })
        .OrderBy(e => e.TimeMs).ToArray();
    foreach (var step in new[] { 1000d / 30, 1000d / 144, 60000d })
    {
        var result = Replay(chart, inputs, step);
        Check(result.Perfect == chart.Count && result.MaxCombo == chart.Count && result.Score(chart.Count) == 1_000_000,
            $"failed {item.Metadata.Title} {chart.Keys}K / {step}");
    }
    await ModChecks.PlayAll(chart);
    Console.WriteLine($"{item.Metadata.Title} {chart.Keys}K: {chart.Count} notes, all 32 Mods passed");
}

static Result Replay(PlayChart chart, PlayInput[] inputs, double step)
{
    var judge = new Judgement(chart);
    double frame = 0;
    foreach (var e in inputs)
    {
        while (frame < e.TimeMs)
        {
            judge.Advance(frame);
            frame += step;
        }
        judge.Apply(e);
    }
    judge.Advance(chart.EndMs + 500);
    return judge.Result;
}

var mixed = new PlayChart(7, [new(6, 0, 500), new(1, 300, 300), new(0, 500, 500), new(2, 600, 600),
    new(3, 700, 700), new(4, 1000, 1500), new(5, 2000, 2500)]);
PlayInput[] replay = [new(40, 6, true), new(80, 6, true), new(585, 0, true), new(735, 2, true),
    new(835.01, 3, true), new(865, 4, true), new(1490, 4, false), new(2000, 5, true), new(2150, 5, false)];
var expected = new Result(1, 1, 2, 3, 0, 3);
foreach (double step in new[] { 5, 33, 10000 })
    Check(Replay(mixed, replay, step) == expected, "timeout order, boundaries, early release and repeat");

var engine = new Clock();
await using var audio = new AudioSession(engine);
var play = new PlaySession(new PlayChart(4, [new(0, 100, 800)]), audio, new("demo", 0, "", 48000, 0));
await play.StartAsync(false, default);
Check(play.PositionMs == -1500, "audio lead");
play.Tick(1600, 1000, 0, true);
play.Tick(1700, 1000);
await audio.StopAsync();
await play.StartAsync(true, default);
Check(play.CountdownMs == 1500, "resume lead");
play.Tick(1000, 1000, 0, true);
play.Tick(2100, 1000);
Check(play.Judge.Result.Perfect == 1, "resume grip");
await play.StartAsync(false, default);
play.Tick(1600, 1000, 0, true);
await play.StartAsync(true, default);
play.Tick(1500, 1000);
Check(play.Judge.Result.Miss == 1 && !play.IsDown(0), "release across pause");
await play.StartAsync(false, default);
Check(play.Judge.Result.Count == 0, "retry");

string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.osz");
try
{
    using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
    {
        zip.CreateEntryFromFile(Path.Combine(demo, "blue_signal_4k.osu"), "pack/map.osu");
        zip.CreateEntryFromFile(Path.Combine(demo, "blue_signal.ogg"), "pack/blue_signal.ogg");
    }
    var packed = (await ChartScanner.ScanAsync(path)).Charts.Single();
    string song;
    using (var opened = PlayFiles.Open(packed, default))
    {
        song = opened.AudioPath;
        Check(File.Exists(song) && opened.Chart.Keys == 4, "osz source");
    }
    Check(!File.Exists(song), "osz temporary cleanup");
    try
    {
        using var stale = PlayFiles.Open(packed with { Sha256 = "invalid" }, default);
        throw new Exception("stale chart accepted");
    }
    catch (InvalidDataException) { }
}
finally { File.Delete(path); }
Console.WriteLine("Play checks passed");

class Clock : IAudioEngine, ITimestampedAudioClock, IAudioRateControl, IAudioMixControl
{
    public AudioEngineStartRequest? Request { get; private set; }
    public double PlaybackRate { get; private set; } = 1;
    public void SetPlaybackRate(double rate) => PlaybackRate = rate;
    public double MusicVolume { get; private set; } = .6;
    public double HitSoundVolume { get; private set; } = 1;
    public double MetronomeVolume { get; private set; }
    public int Clicks { get; private set; }
    public bool TriggerMetronome() { Clicks++; return true; }
    public void SetMixVolumes(double music, double hits, double click) =>
        (MusicVolume, HitSoundVolume, MetronomeVolume) = (music, hits, click);
    public AudioEngineStatus Status { get; set; } = new() { IsRunning = true };
    public double PlaybackTimeMilliseconds { get; private set; }
    public double DurationMilliseconds => 1000;
    public IReadOnlyList<AudioBackendCapabilities> Backends => [];
    public ValueTask<IReadOnlyList<AudioDeviceInfo>> GetOutputDevicesAsync(CancellationToken token) => throw new NotSupportedException();
    public ValueTask StartAsync(AudioEngineStartRequest request, CancellationToken token)
    {
        Request = request;
        PlaybackRate = request.PlaybackRate;
        PlaybackTimeMilliseconds = request.StartMilliseconds - request.LeadInMilliseconds * PlaybackRate;
        return default;
    }
    public bool TryGetPlaybackTimeAtTimestamp(AudioEngineSnapshot snapshot, long stamp, long frequency, out double ms)
    {
        ms = snapshot.PlaybackTimeMilliseconds + stamp * 1000d / frequency * PlaybackRate;
        return true;
    }
    public ValueTask StopAsync(CancellationToken token) => default;
    public ValueTask DisposeAsync() => default;
}
