using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Gameplay;

namespace YokkoNeko.Bridge;

public partial class PlayBridge : Node
{
    [Signal] public delegate void StateChangedEventHandler(string state, string message);
    [Signal] public delegate void ReplayReadyEventHandler(int index, string title, string version, int keys, string player, string profile);
    private readonly CancellationTokenSource lifetime = new();
    private Task? pending;
    private string destination = "";
    private PlayFiles? files;
    private SongCatalog catalog = null!;
    private int chartIndex;
    private RoundPlan nextPlan = new();
    private long scheduled;
    public void Schedule(int remainingMs) => scheduled = remainingMs > 0 ?
        Stopwatch.GetTimestamp() + Math.Min(remainingMs, 10000) * Stopwatch.Frequency / 1000 : 0;
    private ReplayStore traces = null!;
    private IndexedChart current = null!;
    private LocalScore? best, completed;
    private string saveWarning = "";
    public void Configure(int global, int song, int stable, int visual, int music, int hits,
        int from, int to, bool loop) =>
        nextPlan = new(global, song, stable, visual, music, hits, to > from ? new(from, to, loop) : null);

    public Godot.Collections.Dictionary Position()
    {
        var s = session!;
        return new()
        {
            ["at"] = s.Judge.TimeMs, ["end"] = s.TrackEndMs, ["watch"] = s.Replay != null,
            ["automatic"] = s.Mods.IsAutomation, ["speed"] = s.ReplaySpeed,
            ["from"] = s.Plan.Practice?.StartMs ?? -1, ["to"] = s.Plan.Practice?.EndMs ?? -1,
            ["loop"] = s.Plan.Practice?.Loop ?? false
        };
    }

    public void Practice(int from, int to, bool loop) => Submit("playing", token =>
    {
        session!.SetPractice(new(from, to, loop));
        return session.StartAsync(false, token);
    });

    public void WatchSpeed(double speed, bool resume)
    {
        session!.SetReplaySpeed(speed);
        Restart(resume);
    }
    private bool firstStart;
    private bool interrupted;
    internal void InputInterrupted()
    {
        interrupted = true;
        LostFocus();
    }
    private PlaySession? session;
    private AudioSession audio = null!;
    internal PlaySession? Live { get; private set; }
    private SkinSession? skins;
    private PlayField? field;
    private (PreparedSkin? Skin, float Cut, SkinLayout Layout) prepared;
    private readonly StoryboardImages storyImages = new();
    internal Func<string, IVideoDecoder>? OpenVideo { get; set; }
    internal VideoFrames? Video { get; private set; }
    [Export] public StoryboardCanvas? Storyboard { get; set; }
    public bool ShowStoryboard { get; set; } = true;
    public bool Cinema() => Live?.Mods.IsCinema == true;

    [Export] public ModBridge? ModSelector { get; set; }
    [Export] public JudgementBridge? RuleSelector { get; set; }

    public void BindSkins(SkinBridge library, PlayField target)
    {
        skins = library.Session;
        field = target;
    }

    public override void _Ready()
    {
        traces = new(ProjectSettings.GlobalizePath("user://song-select"));
        SetProcess(false);
    }

    public void StartChart(AudioBridge output, SongCatalog catalog, int index, int mode, string device, int hz, int frames,
        string replayPath = "")
    {
        audio = output.Session;
        this.catalog = catalog;
        chartIndex = index;
        firstStart = true;
        var charts = catalog.Charts;
        var local = replayPath.StartsWith("@local:", StringComparison.Ordinal);
        var selected = replayPath.Length == 0 || local ? catalog.Selected(index) : null;
        var plan = nextPlan;
        nextPlan = new();
        var mods = ModSelector?.Active;
        bool showStoryboard = ShowStoryboard;
        var mix = output.MixTrack;
        var judgement = RuleSelector?.Request;
        Submit("prepared", async token =>
        {
            YokkoNeko.Core.Play.PlayReplay? replay = null;
            if (selected == null) (chartIndex, replay) = ReplayFiles.Open(replayPath, charts, index, token);
            var chart = selected ?? charts[chartIndex];
            current = chart;
            if (local)
            {
                var saved = traces.Open(replayPath[7..], SongHistory.Identity(chart), chart.Metadata.Format, chart.Metadata.PlayKeys);
                replay = saved.Replay;
                plan = plan with { RecordedOffset = saved.Offset, Practice = null };
            }
            else if (replay != null)
                plan = plan with { GlobalMs = 0, SongMs = 0, StableMs = 0, Practice = null };
            files = PlayFiles.Open(chart, token, showStoryboard, mix);
            if (files.VideoPath is { } path && OpenVideo is { } open)
                Video = new VideoFrames(() => open(path));
            var profile = judgement?.Resolve(new(chart.Metadata.Osu == null ? null : files.Chart.OverallDifficulty,
                chart.Metadata.BmsRank, chart.Metadata.Keys ?? 0), mods);
            storyImages.Decode(files.TakeStoryboardImages(), token);
            session = new(files.Chart, audio, new(files.AudioPath, (AudioBackendKind)mode, device, hz, frames), mods,
                profile: profile, replay: replay, plan: plan);
            prepared = skins?.PrepareRound(session.Chart.Keys, token) ?? default;
            await session.PrepareSoundsAsync(skins, prepared.Skin?.Mode, token, files.SamplePaths,
                files.MusicRendered).ConfigureAwait(false);
        });
    }

    public void Restart(bool resume)
    {
        long target = scheduled;
        scheduled = 0;
        Submit("playing", token => session!.StartAsync(resume, token, target == 0 ? 0 :
            Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), target).TotalMilliseconds));
    }

    public void PauseRound()
    {
        if (Live?.TryPause(false) == true) Stop("paused");
    }

    public int PausesLeft() => Live?.PausesLeft ?? int.MaxValue;
    public void LostFocus()
    {
        if (Live?.TryPause(true) == true) Stop("paused");
    }

    public void Leave()
    {
        if (pending == null) Stop("select");
    }

    private void Stop(string state) => Submit(state, async _ =>
    {
        if (session != null) await session.StopAsync().ConfigureAwait(false);
        if (state == "results")
        {
            saveWarning = "";
            completed = null;
            if (session is { CanRecord: true, Judge.Failed: false } s)
            {
                string key = SongHistory.Identity(current);
                string? id = null;
                try
                {
                    if (s.Recording is { Overflowed: false } recording)
                        id = traces.Save(key, current.Metadata.Format, s.Chart.Keys, s.Plan.OffsetMs,
                            s.Profile, s.Mods, recording.Inputs);
                    else saveWarning = "回放超出容量";
                }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException
                    or System.Text.Json.JsonException or System.IO.InvalidDataException) { saveWarning = ex.Message; }
                var result = s.Judge.Result;
                completed = new(key, s.Judge.Score, result.Accuracy, result.MaxCombo,
                    DateTimeOffset.UtcNow.ToUnixTimeSeconds(), string.Join(" ", s.Mods.DisplayLabels))
                {
                    Configuration = YokkoNeko.Core.Mods.ManiaModConfigurationCodec.Capture(s.Mods),
                    Judgement = s.Profile, JudgementLabel = s.Judge.Rules.Label,
                    JudgementFingerprint = s.Judge.Rules.Fingerprint, ReplayId = id,
                    Fingerprint = s.Mods.Fingerprint, Keys = s.Chart.Keys, DurationMs = (int)Math.Round(s.PlayedMs),
                    Difficulty = s.Difficulty.Stars, Title = current.Metadata.Title
                };
            }
        }
        if (state == "select")
        {
            if (session != null) await session.ReleaseSoundsAsync().ConfigureAwait(false);
            ReleaseFiles();
        }
    });

    private void ReleaseFiles()
    {
        session = null;
        Video?.Dispose();
        Video = null;
        files?.Dispose();
        files = null;
    }

    private void Submit(string next, Func<CancellationToken, Task> action)
    {
        if (pending != null) throw new InvalidOperationException("Play command already pending");
        field?.EndCapture();
        Live = null;
        destination = next;
        var token = lifetime.Token;
        pending = Task.Run(() => action(token), token);
        SetProcess(true);
        EmitSignal(SignalName.StateChanged, "loading", "");
    }

    internal void InputAt(long at, int lane, bool down) => Tick(at, lane, down);

    private void Tick(long at, int lane = -1, bool down = false)
    {
        if (Live == null) return;
        try
        {
            Live.Tick(at, Stopwatch.Frequency, lane, down);
            if (Live.Finished)
            {
                if (Live.Plan.Practice is { Loop: true }) Restart(false);
                else Stop("results");
            }
        }
        catch (Exception ex)
        {
            field?.EndCapture();
            Live = null;
            SetProcess(false);
            EmitSignal(SignalName.StateChanged, "error", ex.Message);
        }
    }

    public override void _Process(double delta)
    {
        if (pending == null)
        {
            long at = Stopwatch.GetTimestamp();
            field?.DrainKeyboard(at);
            Tick(at);
            return;
        }
        if (!pending.IsCompleted) return;
        string error = pending.Exception?.GetBaseException().Message ?? "";
        pending = null;
        if (error.Length != 0) destination = "error";
        if (destination is "error" or "select") storyImages.Dispose();
        if (destination == "prepared")
        {
            // GPU upload precedes the audio lead-in. Restarts reuse the field's textures.
            try
            {
                field?.PrepareSkin(prepared.Skin, prepared.Cut, prepared.Layout);
                Storyboard?.Upload(storyImages.Images, session?.Chart.Storyboard, field?.Textures, prepared.Skin?.ImageNames);
            }
            finally
            {
                storyImages.Dispose();
                prepared = default;
            }
            Restart(false);
            return;
        }
        if (destination == "playing")
        {
            Live = session;
            if (firstStart && session?.Replay is { } replay)
            {
                var chart = catalog.Selected(chartIndex).Metadata;
                EmitSignal(SignalName.ReplayReady, chartIndex, chart.TitleUnicode ?? chart.Title, chart.Difficulty,
                    session.Chart.Keys, replay.Player, session.Judge.Rules.Label);
            }
            else if (firstStart) catalog.Started(chartIndex);
            firstStart = false;
        }
        if (destination == "results" && session != null)
        {
            var fingerprint = session.Mods.Fingerprint;
            best = catalog.History.For(SongHistory.Identity(current)).Where(row =>
                row.Fingerprint == fingerprint && row.JudgementFingerprint == session.Judge.Rules.Fingerprint)
                .MaxBy(row => row.Score);
            if (completed != null)
            {
                // Wait across frames so immediate replay, profile and result actions see a durable score
                // or an explicit warning. Never block Godot on the disk flush.
                catalog.History.Record(completed);
                pending = catalog.History.FlushAsync();
                destination = "scored";
                return;
            }
        }
        if (destination == "scored") destination = "results";
        SetProcess(Live != null);
        if (interrupted && destination == "paused") error = Tr("studio.interrupted");
        interrupted = false;
        EmitSignal(SignalName.StateChanged, destination, error);
    }

    public Godot.Collections.Dictionary Results()
    {
        var result = session!.Judge.Result;
        var timing = session.Judge.Analysis!;
        return new()
        {
            ["failure"] = session.Judge.Health.Failed.ToString(), ["mods"] = string.Join("  ", session.Mods.DisplayLabels),
            ["chart"] = SongHistory.Identity(current), ["index"] = chartIndex,
            ["title"] = current.Metadata.Title, ["version"] = current.Metadata.Difficulty,
            ["early"] = timing.Early, ["late"] = timing.Late, ["hits"] = timing.Hits,
            ["mean"] = timing.MeanMs, ["median"] = timing.MedianMs, ["spread"] = timing.SpreadMs,
            ["histogram"] = timing.Histogram(), ["curve"] = timing.Curve(),
            ["stars"] = session.Difficulty.Stars, ["previous"] = best?.Score ?? -1,
            ["personal"] = best?.Accuracy * 100 ?? -1, ["replay"] = completed?.ReplayId ?? "",
            ["score_warning"] = completed != null ? catalog.History.ScoreError ?? "" : "",
            ["warning"] = saveWarning, ["practice"] = session.Plan.Practice != null, ["watched"] = session.HasRecordedInput,
            ["multiplier"] = session.Mods.ScoreMultiplier, ["fingerprint"] = session.Mods.Fingerprint,
            ["score"] = session.Judge.Score, ["accuracy"] = result.Accuracy * 100,
            ["judgement"] = session.Judge.Rules.Label, ["judgement_key"] = session.Judge.Rules.Fingerprint,
            ["grades"] = JudgementBridge.Breakdown(session.Judge),
            ["combo"] = result.MaxCombo, ["perfect"] = result.Perfect, ["great"] = result.Great,
            ["good"] = result.Good, ["miss"] = result.Miss
        };
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        try { pending?.GetAwaiter().GetResult(); }
        catch (Exception ex) { GD.PushWarning(ex.Message); }
        try
        {
            if (session != null)
            {
                session.StopAsync().AsTask().GetAwaiter().GetResult();
                session.ReleaseSoundsAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        finally
        {
            storyImages.Dispose();
            ReleaseFiles();
            lifetime.Dispose();
        }
    }
}
