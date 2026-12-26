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

    public void SetOffsets(int global, int song, int stable, int visual)
    {
        if (destination is not ("paused" or "results") || pending != null || driver != null || session == null)
            throw new InvalidOperationException("No idle round to retune");
        session.SetOffsets(global, song, stable, visual);
    }

    private static Variant Suggestion(PlaySession s) =>
        s.SuggestedSongMs is int value ? Variant.From(value) : default;

    public Godot.Collections.Dictionary Position()
    {
        var s = session!;
        var song = current.Metadata;
        bool holding = false;
        if (destination == "paused" && !s.HasRecordedInput)
            for (int lane = 0; lane < s.Chart.Keys && !holding; lane++)
                holding = s.Judge.Holding(lane);
        return new()
        {
            ["holding"] = holding,
            ["title"] = SongCatalog.Title(song), ["artist"] = SongCatalog.Artist(song),
            ["keys"] = s.Chart.Keys, ["layout"] = LayoutName(), ["version"] = song.Difficulty, ["player"] = s.Replay?.Player ?? "",
            ["at"] = Live?.JudgementTimeMs ?? s.PausedTimeMs, ["end"] = s.TrackEndMs, ["watch"] = s.Replay != null,
            ["automatic"] = s.Mods.IsAutomation, ["speed"] = s.ReplaySpeed,
            ["offset_ms"] = s.Plan.OffsetMs, ["visual_ms"] = s.Plan.DisplayDelayMs,
            ["suggestion"] = destination == "paused" ? Suggestion(s) : default,
            ["from"] = s.Plan.Practice?.StartMs ?? -1, ["to"] = s.Plan.Practice?.EndMs ?? -1,
            ["loop"] = s.Plan.Practice?.Loop ?? false
        };
    }

    private Action<string>? pausedDone;

    // Serialize pause-only resource work with restart, leave and teardown. A failed
    // selection belongs to the picker, not the round's terminal error screen.
    internal void DuringPause(Func<PlaySession, PlayFiles, CancellationToken, Task> job, Action<string> done)
    {
        if (destination != "paused" || pending != null || session == null || files == null)
            throw new InvalidOperationException("No idle paused round");
        pausedDone = done;
        var token = lifetime.Token;
        pending = Task.Run(() => job(session, files, token), token);
        SetProcess(true);
    }

    public void WatchSpeed(double speed, int resumeLeadMs)
    {
        session!.SetReplaySpeed(speed);
        Restart(true, resumeLeadMs);
    }
    private bool firstStart;
    private string? interruption;
    private bool resuming;
    private CancellationTokenSource? exclusiveStart;
    private string playError = "";
    private PlaySession? session;
    private AudioSession audio = null!;
    private RoundDriver? driver;
    internal PlayFrame? Live => driver?.Frame;
    internal void LatchReceptors() => driver?.LatchReceptors();
    internal IRoundKeyboard? Keyboard { get; set; }
    internal int RawMask => driver?.RawMask ?? 0;
    public bool RawInputEnabled { get; set; } = true;
    public bool ShowTiming { get; set; }
    internal ExclusiveOutputIssue OutputFallback => audio.Snapshot.Status.ExclusiveFallbackReason;
    public bool ManualInput() => Live is { HasRecordedInput: false };
    public string LayoutName() => session is not { } s ? "" :
        s.Chart.Bms == default ? $"{s.Chart.Keys}K" : s.Chart.Bms.Label;
    private SkinSession? skins;
    private PlayField? field;
    private (PreparedSkin? Skin, float Cut, SkinLayout Layout) prepared;
    private readonly StoryboardImages storyImages = new();
    internal Func<string, IVideoDecoder>? OpenVideo { get; set; }
    internal VideoSequence? Video { get; private set; }
    internal VideoSequence? LayerVideo { get; private set; }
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
        string replayPath = "", bool autoScratch = false, bool preferExclusive = false)
    {
        audio = output.Session;
        this.catalog = catalog;
        chartIndex = index;
        firstStart = true;
        var charts = catalog.Charts;
        var local = replayPath.StartsWith("@local:", StringComparison.Ordinal);
        var selected = replayPath.Length == 0 || local ? catalog.Selected(index) : null;
        var plan = nextPlan with { Stars = catalog.Algorithm };
        nextPlan = new();
        var mods = ModSelector?.Active;
        var ratings = catalog.Stars;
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
                var meta = chart.Metadata;
                var saved = traces.Open(replayPath[7..], SongHistory.Identity(chart), meta.Format, meta.LaneCount,
                    meta.HasScratch ? meta.Bms(true).Lanes : null);
                replay = saved.Replay;
                autoScratch = meta.HasScratch && replay.Keys != meta.LaneCount;
                plan = plan with { RecordedOffset = saved.Offset, Practice = null };
            }
            else if (replay != null)
                plan = plan with { GlobalMs = 0, SongMs = 0, StableMs = 0, Practice = null };
            files = PlayFiles.Open(chart, token, showStoryboard, mix, autoScratch: autoScratch);
            if (files.Videos.Length > 0 && OpenVideo is { } open)
            {
                if (files.Videos.Where(v => !v.Foreground).ToArray() is { Length: > 0 } back)
                    Video = new VideoSequence(back, open);
                if (files.Videos.Where(v => v.Foreground).ToArray() is { Length: > 0 } front)
                    LayerVideo = new VideoSequence(front, open);
            }
            var profile = judgement?.Resolve(new(chart.Metadata.Osu == null ? null : files.Chart.OverallDifficulty,
                chart.Metadata.BmsRank, chart.Metadata.Keys ?? 0), mods);
            storyImages.Decode(files.TakeStoryboardImages(), token, files.Chart.Storyboard is { FitToStage: false });
            var track = new AudioEngineStartRequest(files.AudioPath, (AudioBackendKind)mode, device, hz, frames)
                { PreferExclusive = preferExclusive };
            // PlayFiles.Open has verified this difficulty's content hash.
            var preparedDifficulty = replay == null && mods != null && ratings.Matches(plan.Stars, mods, autoScratch)
                ? ratings.Get(chartIndex)?.Difficulty : null;
            session = new(files.Chart, audio, track, mods, profile: profile, replay: replay, plan: plan,
                preparedDifficulty: preparedDifficulty);
            prepared = skins?.PrepareRound(session.Chart, token) ?? default;
            await session.PrepareSoundsAsync(skins, prepared.Skin, token, files.SamplePaths,
                files.MusicRendered).ConfigureAwait(false);
        });
    }

    public void Restart(bool resume, int resumeLeadMs = PlaySession.DefaultLeadMs)
    {
        resuming = resume;
        long target = scheduled;
        scheduled = 0;
        Submit("playing", token => session!.StartAsync(resume, token, target == 0 ? 0 :
            Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), target).TotalMilliseconds, resumeLeadMs));
    }

    public void PauseRound() => Tick(Stopwatch.GetTimestamp(), pause: true);
    public void InputInterrupted()
    {
        if (driver == null) return;
        interruption = "studio.interrupted";
        Stop("paused");
    }
    public int PausesLeft() => Live == null ? int.MaxValue : session!.PausesLeft;
    public void LostFocus()
    {
        exclusiveStart?.Cancel();
        Tick(Stopwatch.GetTimestamp(), pause: true, lostFocus: true);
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
                    Difficulty = s.Difficulty.Stars, StarSystem = s.Difficulty.Algorithm, Title = current.Metadata.Title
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
        LayerVideo?.Dispose();
        LayerVideo = null;
        files?.Dispose();
        files = null;
    }

    private void Submit(string next, Func<CancellationToken, Task> action)
    {
        if (pending != null) throw new InvalidOperationException("Play command already pending");
        driver?.Dispose();
        driver = null;
        destination = next;
        if (next == "playing" && session!.MayOpenExclusive)
            exclusiveStart = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var token = exclusiveStart?.Token ?? lifetime.Token;
        // A focus cancellation must still let the session initialize the
        // paused chart. Only scene teardown can cancel scheduling altogether.
        pending = Task.Run(() => action(token), lifetime.Token);
        SetProcess(true);
        EmitSignal(SignalName.StateChanged, "loading", "");
    }

    internal void InputAt(long at, int lane, bool down) => Tick(at, lane, down);

    private void Tick(long at, int lane = -1, bool down = false, bool pause = false, bool lostFocus = false)
    {
        if (driver == null) return;
        try
        {
            bool paused = false;
            if (pause) paused = driver.TryPause(at, lostFocus);
            else if (lane >= 0) driver.Input(new(at, lane, down));
            else driver.Update(at);
            if (driver.Interrupted)
            {
                interruption = driver.OutputInterrupted ? "audio.interrupted" : "studio.interrupted";
                Stop("paused");
            }
            else if (driver.Frame.Finished)
            {
                if (session!.Plan.Practice is { Loop: true }) Restart(false);
                else Stop("results");
            }
            else if (paused) Stop("paused");
        }
        catch (Exception ex)
        {
            playError = ex.Message;
            Stop("error");
        }
    }

    public override void _Process(double delta)
    {
        if (pending == null)
        {
            long now = Stopwatch.GetTimestamp();
            // Submit idle edges at their deadlines before advancing the audio clock to this frame.
            if (Live is { Chart.Bms.Manual: true, HasRecordedInput: false }) field?.ReleaseIdleScratch(now);
            Tick(now);
            return;
        }
        if (!pending.IsCompleted) return;
        var failure = pending.Exception?.GetBaseException();
        bool cancelledStart = exclusiveStart?.IsCancellationRequested == true;
        exclusiveStart?.Dispose();
        exclusiveStart = null;
        if (cancelledStart && failure is null or IAudioOutputError)
        {
            // Also covers the race where Start succeeded just before focus loss.
            pending = null;
            resuming = false;
            Stop("paused");
            return;
        }
        string error = failure != null ? AudioOutputMessage.Error(this, failure) : playError;
        playError = "";
        pending = null;
        if (pausedDone is { } complete)
        {
            pausedDone = null;
            SetProcess(false);
            complete(error);
            return;
        }
        if (resuming && destination == "playing" && failure is IAudioOutputError outputError)
        {
            destination = "paused";
            if (outputError.ExclusiveIssue == ExclusiveOutputIssue.None) interruption = "audio.interrupted";
        }
        else if (error.Length != 0) destination = "error";
        resuming = false;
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
            try
            {
                driver = new(session!, RawInputEnabled ? Keyboard : null,
                    field?.PhysicalKeys(session!.Chart.Keys) ?? [], ShowTiming);
            }
            catch (Exception ex)
            {
                playError = ex.Message;
                Stop("error");
                return;
            }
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
                row.Fingerprint == fingerprint && row.JudgementFingerprint == session.Judge.Rules.Fingerprint &&
                (!current.Metadata.HasScratch || row.Keys == session.Chart.Keys))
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
        if (interruption != null && destination == "paused") error = Tr(interruption);
        interruption = null;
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
            ["suggestion"] = Suggestion(session),
            ["mean"] = timing.MeanMs, ["median"] = timing.MedianMs, ["spread"] = timing.SpreadMs,
            ["histogram"] = timing.Histogram(), ["curve"] = timing.Curve(),
            ["stars"] = session.Difficulty.Stars, ["previous"] = best?.Score ?? -1,
            ["star_system"] = session.Difficulty.Algorithm.ToString(),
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
        driver?.Dispose();
        driver = null;
        Keyboard?.Dispose();
        lifetime.Cancel();
        try { pending?.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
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
            exclusiveStart?.Dispose();
            lifetime.Dispose();
        }
    }
}
