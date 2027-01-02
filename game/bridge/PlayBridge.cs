using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Dans;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Gameplay;

namespace YokkoNeko.Bridge;

public partial class PlayBridge : Node
{
    [Signal] public delegate void StateChangedEventHandler(string state, string message);
    [Signal] public delegate void HudPreparingEventHandler(int keys, string skin);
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
    internal IndexedChart CurrentChart => current;
    public string ChartFormatName => current?.FormatName ?? "";
    private LocalScore? best, completed;
    private double goalReached;
    private ScoreRace? race;
    internal RivalBoard? Rival => ShowRace && session?.CanRecord == true ? race?.Ready : null;
    internal ReplayStudy? Review() => destination == "results" && pending == null && session != null
        ? ReplayStudy.Capture(session) : null;
    internal YokkoNeko.Core.Play.JudgementSource Source => YokkoNeko.Core.Play.JudgementSource.From(
        current.Metadata, current.Metadata.Osu == null ? null : session!.Chart.OverallDifficulty);
    private const string ReplayLimit = "studio.trace_limit";
    private string saveWarning = "";
    public void Configure(int global, int song, int stable, int visual, int music, int hits,
        int from, int to, bool loop) =>
        nextPlan = new(global, song, stable, visual, music, hits, to > from ? new(from, to, loop) : null);

    public void SetOffsets(int global, int song, int stable, int visual)
    {
        if (destination is not ("paused" or "results") || pending != null || driver != null || session == null)
            throw new InvalidOperationException("issue.round.retune");
        session.SetOffsets(global, song, stable, visual);
    }

    public void SetPausedMix(int music, int hits)
    {
        if (destination != "paused" || pending != null || driver != null || session == null)
            throw new InvalidOperationException("issue.round.retune");
        session.SetPausedMix(music, hits);
    }

    private static Variant Suggestion(PlaySession s) =>
        s.SuggestedSongMs is int value ? Variant.From(value) : default;

    public Godot.Collections.Dictionary Position()
    {
        var s = session!;
        var song = current.Metadata;
        var position = new Godot.Collections.Dictionary
        {
            ["holding"] = false, ["countdown_ms"] = Live?.CountdownMs ?? 0, ["format"] = current.FormatName,
            ["title"] = SongCatalog.Title(song), ["artist"] = SongCatalog.Artist(song), ["creator"] = song.Creator,
            ["source"] = song.Osu?.Source ?? "", ["ranked_status"] = SongIndex.RankedStatus(song),
            ["cs"] = song.Osu?.CircleSize ?? s.Chart.Keys, ["ar"] = song.Osu?.ApproachRate ?? -1,
            ["keys"] = s.Chart.Keys, ["layout"] = LayoutName(), ["version"] = song.Difficulty, ["player"] = s.Replay?.Player ?? "",
            ["at"] = Live?.JudgementTimeMs ?? s.PausedTimeMs, ["watch"] = s.HasRecordedInput,
            ["end"] = s.HasRecordedInput ? (int)Math.Ceiling(s.ReplayEndMs) : s.TrackEndMs,
            ["trace"] = ShowPresses, ["clip"] = s.ReviewTarget.HasValue,
            ["show_offsets"] = ShowReplayOffsets, ["has_offsets"] = s.ReplayOffsets is { Count: > 0 },
            ["automatic"] = s.Mods.IsAutomation, ["cinema"] = s.Mods.IsCinema, ["speed"] = s.ReplaySpeed,
            ["momo"] = s.HasCustomAutoplay,
            ["replay_density"] = destination == "paused" ? s.ReplayDensity.ToArray() : Array.Empty<byte>(),
            ["offset_ms"] = s.Plan.OffsetMs, ["visual_ms"] = s.Plan.DisplayDelayMs,
            ["suggestion"] = destination == "paused" ? Suggestion(s) : default,
            ["from"] = s.Plan.Practice?.StartMs ?? -1, ["to"] = s.Plan.Practice?.EndMs ?? -1,
            ["loop"] = s.Plan.Practice?.Loop ?? false
        };
        if (s.Dan is { } dan) position["dan"] = DanReport.Pack(dan);
        if (destination == "paused" && pending == null)
        {
            // The driver has released the session. Never sample a live judge from the menu.
            var result = s.Judge.Result;
            int lanes = s.RegripMask;
            position["holding"] = lanes != 0;
            position["regrip"] = lanes;
            position["accuracy"] = result.Accuracy * 100;
            position["combo"] = result.Combo;
            position["miss"] = result.Mistakes;
            position["pauses"] = s.Pauses;
            position["retries"] = s.Retries;
            position["pauses_left"] = s.PausesLeft == int.MaxValue ? -1 : s.PausesLeft;
            position["note_density"] = s.NoteDensity.ToArray();
            position["chart_end"] = s.TrackEndMs;
        }
        return position;
    }

    private Action<string>? pausedDone;

    // Serialize pause-only resource work with restart, leave and teardown. A failed
    // selection belongs to the picker, not the round's terminal error screen.
    internal void DuringPause(Func<PlaySession, PlayFiles, CancellationToken, Task> job, Action<string> done)
    {
        if (destination != "paused" || pending != null || session == null || files == null)
            throw new InvalidOperationException("issue.round.paused");
        pausedDone = done;
        var token = lifetime.Token;
        pending = Task.Run(() => job(session, files, token), token);
        SetProcess(true);
    }

    private ReplayTransport? playback;
    private string? afterReplayMove;
    public double ReplayPositionMs => playback?.PositionMs ?? 0;
    public double ReplaySpeed => playback?.Speed ?? 1;
    public double ReplayRate => playback?.EffectiveSpeed ?? 1;
    public double ReplayMinSpeed => ReplayTransport.MinSpeed;
    public double ReplayMaxSpeed => ReplayTransport.MaxSpeed;
    public bool ReplayPaused => playback?.Paused ?? false;

    public void ControlReplay(string action, double value = 0)
    {
        if (playback == null || afterReplayMove != null) return;
        if (pending == null && destination == "playing") Tick(Stopwatch.GetTimestamp());
        if (playback == null) return;
        switch (action)
        {
            case "toggle": playback.Toggle(); break;
            case "seek": playback.Seek(value); break;
            case "offset": playback.Offset(value); break;
            case "jump": playback.Jump(value > 0); break;
            case "step": playback.Step(value > 0); break;
            case "speed": playback.SetSpeed(value); break;
            case "boost": playback.FastForward(value != 0); break;
            default: return;
        }
        RunReplayCommand();
    }

    private bool RunReplayCommand()
    {
        try
        {
            if (playback?.Begin() is not { } move) return false;
            resuming = !playback.Paused;
            Submit(resuming ? "playing" : "replay_paused", move);
        }
        catch (Exception ex)
        {
            playError = Runtime.FailureReason.Describe(ex);
            Stop("error");
        }
        return true;
    }

    public void WatchSpeed(double speed)
    {
        if (destination != "paused" || pending != null || session?.HasRecordedInput != true) return;
        session.SetReplaySpeed(speed);
        Restart(true, 0);
    }

    public void SeekReplay(int positionMs, double speed)
    {
        if (destination != "paused" || pending != null || session?.HasRecordedInput != true) return;
        resuming = true;
        Submit("playing", token =>
        {
            session.SetReplaySpeed(speed);
            return session.SeekReplayAsync(positionMs, token);
        });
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
    internal YokkoNeko.Core.ChartMetadata? PlayingMetadata => pending == null ? current?.Metadata : null;
    internal RoundPresence? Presence()
    {
        if (pending != null || session == null || destination is not ("playing" or "replay_paused" or "paused" or "results"))
            return null;
        var song = current.Metadata;
        return RoundPresence.Capture(session, Live, SongCatalog.Title(song), SongCatalog.Artist(song),
            song.Difficulty, LayoutName(), destination == "results", destination != "playing");
    }
    public bool FailureMotion { get; set; }
    public void SkipOutro()
    {
        if (destination == "results" && pending == null) session?.Outro.Skip();
    }
    internal BroadcastTap? Broadcast { get; set; }
    internal void LatchReceptors() => driver?.LatchReceptors();
    internal IRoundKeyboard? Keyboard { get; set; }
    internal int RawMask => driver?.RawMask ?? 0;
    public bool RawInputEnabled { get; set; } = true;
    public bool ShowTiming { get; set; }
    public bool ShowDanMeter { get; set; }
    public bool ShowCurve { get; set; }
    public bool ShowRace { get; set; } = true;
    private bool showPresses;
    public bool ShowPresses
    {
        get => showPresses;
        set { showPresses = value; this.field?.RedrawField(); }
    }
    private bool showReplayOffsets;
    public bool ShowReplayOffsets
    {
        get => showReplayOffsets;
        set { showReplayOffsets = value; this.field?.RedrawField(); }
    }
    internal ExclusiveOutputIssue OutputFallback => audio.Snapshot.Status.ExclusiveFallbackReason;
    public bool ManualInput() => Live is { HasRecordedInput: false };
    public bool AcceptsLaneInput() => Live is { AcceptsLaneInput: true };
    public string LayoutName() => session is not { } s ? "" :
        s.Chart.Bms == default ? $"{s.Chart.Keys}K" : s.Chart.Bms.Label;
    private SkinSession? skins;
    private PlayField? field;
    internal (SkinTarget Chart, PlayField Field)? PausedAppearance =>
        destination == "paused" && session != null && this.field != null ? (session.Chart, this.field) : null;
    private (PreparedSkin? Skin, float Cut, SkinLayout Layout, StageClearance? Clearance) prepared;
    private readonly StoryboardImages storyImages = new();
    internal Func<string, IVideoDecoder>? OpenVideo { get; set; }
    internal VideoTracks? Videos { get; private set; }
    [Export] public StoryboardCanvas? Storyboard { get; set; }
    public bool ShowStoryboard { get; set; } = true;
    public bool ShowVideo { get; set; } = true;
    public bool Cinema() => Live?.Mods.IsCinema == true;

    [Export] public ModBridge? ModSelector { get; set; }
    [Export] public JudgementBridge? RuleSelector { get; set; }
    [Export] public SongPreview? Preview { get; set; }
    private YokkoNeko.Core.Play.ChartPattern? roundPattern;
    private MsdCalculator? patternCalculator;
    private RatingCalculator? ratingCalculator;

    public void BindField(PlayField target) => field = target;
    public void BindSkins(SkinBridge library) => skins = library.Session;

    public override void _Ready()
    {
        traces = new(ProjectSettings.GlobalizePath("user://song-select"));
        SetProcess(false);
    }

    public bool EventRound { get; set; }

    public void StartChart(AudioBridge output, SongCatalog catalog, int index, int mode, string device, int hz, int frames,
        string replayPath = "", bool autoScratch = false, bool preferExclusive = false, bool autoplay = false,
        DanTicket? ticket = null, bool localSolo = false)
    {
        audio = output.Session;
        this.catalog = catalog;
        chartIndex = index;
        firstStart = true;
        // Start each recording with a clear field. Section reviews opt in below.
        showPresses = showReplayOffsets = false;
        var charts = catalog.Charts;
        var local = replayPath.StartsWith("@local:", StringComparison.Ordinal);
        bool inBounds = (uint)index < charts.Length;
        var selected = inBounds && (replayPath.Length == 0 || local) ? catalog.Selected(index) : null;
        var plan = nextPlan with { Stars = catalog.Algorithm };
        nextPlan = new();
        var launch = ticket?.Launch;
        if (launch?.Challenge.Run != null) autoScratch = false;
        bool validCourse = ticket == null || inBounds && launch?.Index == index && replayPath.Length == 0 &&
            ReferenceEquals(ticket.Chart, charts[index]);
        if (launch != null) plan = plan with { Dan = launch.Challenge, Practice = launch.Practice };
        bool challenge = EventRound && ticket == null && replayPath.Length == 0;
        EventRound = false;
        var configured = challenge ? ManiaModSet.Empty : plan.Dan?.Mods ?? ModSelector?.Active;
        var mods = ticket == null && !challenge ? ModSelector?.ForChart(index) : configured;
        Func<PlayChart, ManiaModSet, CancellationToken, PlayInput[]?>? performer = null;
#if GODOT_WINDOWS
        if (localSolo && !challenge && ticket == null && replayPath.Length == 0 && plan.Practice == null &&
            plan.Dan == null && mods?.IsCinema != true &&
            Windows.Autoplay.MomoPlayer.Enabled(autoplay || mods?.IsDeveloperAutoplay == true))
        {
            autoplay = false;
            if (mods?.IsDeveloperAutoplay == true)
                configured = mods = mods.With(ManiaModId.Autoplay, false);
            performer = Windows.Autoplay.MomoPlayer.Generate;
        }
#endif
        if (!challenge && ticket == null && replayPath.Length == 0 && ModSelector?.IsNsvFor(index) == true)
            plan = plan with { MarkedSv = true };
        if (autoplay && replayPath.Length == 0 && ticket == null)
        {
            mods = (mods ?? ManiaModSet.Empty).With(ManiaModId.Autoplay, true);
            configured = mods;
        }
        var ratings = catalog.Stars;
        patternCalculator = Preview?.PatternCalculator;
        ratingCalculator = Preview?.Ratings;
        roundPattern = inBounds && configured != null && ratings.Matches(plan.Stars, configured, autoScratch)
            ? ratings.PatternFor(index) : null;
        bool showStoryboard = ShowStoryboard;
        bool showVideo = ShowVideo;
        var mix = output.MixTrack;
        var judgement = RuleSelector?.Request;
        Submit("prepared", async token =>
        {
            if (!validCourse || !inBounds && (replayPath.Length == 0 || local))
                throw new System.IO.InvalidDataException("issue.library.changed");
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
            }
            if (replay != null)
            {
                autoScratch = chart.Metadata.HasScratch && replay.Keys != chart.Metadata.LaneCount;
                plan = plan with { GlobalMs = 0, SongMs = 0, StableMs = 0, Practice = null,
                    RecordedOffset = replay.RecordedOffsetMs };
            }
            files = PlayFiles.Open(chart, token, showStoryboard, mix, autoScratch: autoScratch, video: showVideo);
            if (plan.Dan == null && plan.Practice == null &&
                DanMarathons.ForResults(chart, files.Chart, token) is { Length: > 0 } songs)
                plan = plan with { DanSongs = songs };
            if (files.Videos.Length > 0 && OpenVideo is { } open)
                Videos = new(files.Videos, open);
            var profile = challenge ? Runtime.Online.EventPage.Rules(SongHistory.Identity(chart)).Judge : plan.Dan?.Rules.Profile ??
                judgement?.Resolve(YokkoNeko.Core.Play.JudgementSource.From(chart.Metadata,
                    chart.Metadata.Osu == null ? null : files.Chart.OverallDifficulty), mods);
            plan = plan with { NoPause = challenge ? false : profile == null ? null : judgement?.NoPauseFor(profile.Family) };
            storyImages.Decode(files.TakeStoryboardImages(), token, files.Chart.Storyboard?.Bga != null);
            var track = new AudioEngineStartRequest(files.AudioPath, (AudioBackendKind)mode, device, hz, frames)
                { PreferExclusive = preferExclusive, VirtualDurationMs = files.VirtualDurationMs };
            // PlayFiles.Open has verified this difficulty's content hash.
            var playable = replay == null && configured != null && ratings.Matches(plan.Stars, configured, autoScratch)
                ? ratings.Prepare(chartIndex, token, files.Chart) : null;
            var preparedDifficulty = playable != null ? ratings.Get(chartIndex)?.Difficulty : null;
            session = new(files.Chart, audio, track, mods, profile: profile, replay: replay, plan: plan,
                preparedDifficulty: preparedDifficulty, preparedChart: playable, calculator: patternCalculator,
                token: token, modelSource: performer);
            var stage = skins?.PrepareRound(session.Chart, token) ?? default;
            var clearance = StageClearance.Measure(stage.Skin, stage.Layout, token);
            await session.PrepareSoundsAsync(skins, stage.Skin, token, files.SamplePaths,
                files.MusicRendered).ConfigureAwait(false);
            prepared = (stage.Skin, stage.Cut, stage.Layout, clearance);
        });
    }

    public Godot.Collections.Dictionary ReviewChart() => catalog.ChartDetails(chartIndex);

    public OffsetPlotData? OffsetPlot() =>
        destination == "results" && pending == null && session?.Judge.Timings?.Offsets is { Count: > 0 } offsets
            ? new OffsetPlotData { Series = offsets } : null;

    public void ReviewSection(int index, bool practice) => ReviewSelection(index, practice, null);
    public void ReviewMoment(int at, bool practice) => ReviewSelection(-1, practice, at);

    private void ReviewSelection(int index, bool practice, int? at)
    {
        if (pending != null || session?.Judge.Misses is not { } log || session.HasCustomAutoplay && !practice) return;
        YokkoNeko.Core.Play.MissMap.Section section;
        bool onField = destination is "playing" or "replay_paused";
        if (at.HasValue)
        {
            if (destination != "results" || !session.TryReviewMoment(at.Value, out section)) return;
        }
        else if ((destination == "paused" || onField) && practice && session.ReviewTarget is { } selected) section = selected;
        else
        {
            var sections = log.Sections();
            if (destination != "results" || (uint)index >= sections.Length) return;
            section = sections[index];
        }
        race?.Dispose();
        race = null;
        completed = null;
        showPresses = showReplayOffsets = !practice;
        var playerPlan = practice ? nextPlan : null;
        if (practice) nextPlan = new();
        Submit("playing", async token =>
        {
            if (onField) await session.StopAsync().ConfigureAwait(false);
            await session.ReviewSectionAsync(current.Metadata.Format,
                SongHistory.Identity(current), section, practice, token, playerPlan).ConfigureAwait(false);
        });
    }

    internal DanLaunch? BmsStage(DanProgress progress, DanEntry entry, bool retry)
    {
        if (pending != null || session?.Dan is not { Challenge.Run: { } run } attempt ||
            attempt.Challenge.Rules.ClearKey != entry.Rules.ClearKey) return null;
        if (retry) return run.Stage > 1 ? progress.Start(entry, 0, false, attempt.Challenge.Mods) : null;
        return destination == "results" ? progress.Next(entry, attempt, session.Judge) : null;
    }

    public void Restart(bool resume, int resumeLeadMs = PlaySession.DefaultLeadMs) =>
        StartPlayback(resume, resumeLeadMs, retry: !resume && !firstStart);

    private void StartPlayback(bool resume = false, int resumeLeadMs = PlaySession.DefaultLeadMs, bool retry = false)
    {
        if (retry && pending == null && destination is ("paused" or "playing")) RecordAttempt(false);
        if (!resume && (firstStart || destination == "results" || ShowRace != (race != null)))
        {
            race?.Dispose();
            race = ShowRace && session is { CanRecord: true } ? new(session, current, catalog.History, traces) : null;
        }
        // Let the view upload any layout images before the audio lead-in.
        if (field != null && session != null)
            EmitSignal(SignalName.HudPreparing, session.Chart.Keys, field.HudSkinId());
        resuming = resume;
        long target = scheduled;
        scheduled = 0;
        bool danMeter = ShowDanMeter;
        var estimator = Preview?.DanEstimator;
        bool curve = ShowCurve || Broadcast?.Feed != null;
        var pressure = catalog.Pressure;
        var history = catalog.History;
        bool refreshTarget = !resume && (firstStart || destination == "results") &&
            session is { CanRecord: true, Plan.Dan: null, Mods.HasDynamicRate: false };
        Submit("playing", token =>
        {
            if (refreshTarget)
                session!.SetPersonalTarget(new TrainingGoals(history).NextTarget(
                    SongHistory.Identity(current), session.Chart.Keys, session.Mods.PlaybackRate));
            if (danMeter)
            {
                try { session!.PrepareDanMeter(estimator, patternCalculator, token); }
                catch (Exception ex) when (ex is not OutOfMemoryException && !token.IsCancellationRequested)
                {
                    IssueLog.Warn(ex);
                }
            }
            if (curve && session!.Curve == null)
                session.PrepareCurve(pressure, session.HasRecordedInput ? null :
                    chart => SectionHistory.Latest(history, traces, current, chart, session.Mods, token), token);
            return retry ? session!.RetryAsync(token) : session!.StartAsync(resume, token, target == 0 ? 0 :
                Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), target).TotalMilliseconds, resumeLeadMs);
        });
    }

    public int AdjustSong(int delta) => driver?.AdjustSong(Stopwatch.GetTimestamp(), delta) ?? int.MinValue;

    public double IntroSkipMs() => Live?.IntroSkipMs ?? 0;

    public bool SkipIntro()
    {
        if (session == null || IntroSkipMs() <= 0) return false;
        // A click can arrive after a stalled frame. Check the current audio time
        // before stopping the writer so a late skip cannot rewind a live round.
        Tick(Stopwatch.GetTimestamp());
        if (IntroSkipMs() <= 0) return false;
        if (playback != null)
        {
            playback.SkipIntro();
            return RunReplayCommand();
        }
        Submit("playing", async token =>
        {
            await session.StopAsync().ConfigureAwait(false);
            await session.StartAsync(false, token, skipIntro: true).ConfigureAwait(false);
        }, skipping: true);
        return true;
    }

    public void PauseRound()
    {
        if (playback?.Busy == true) afterReplayMove ??= "paused";
        else if (destination == "replay_paused" && pending == null) Stop("paused");
        else Tick(Stopwatch.GetTimestamp(), pause: true);
    }
    public void InputInterrupted()
    {
        if (driver == null) return;
        interruption = "studio.interrupted";
        Stop("paused");
    }
    public bool ExitOnPause() => Live != null && session!.ExitOnPause;
    public int PausesLeft() => Live == null ? int.MaxValue : session!.PausesLeft;
    public int DanStage() => Live?.DanStage ?? 0;
    public double DanGauge() => Live?.Health ?? 0;
    public void SetInputActive(bool active) => Tick(Stopwatch.GetTimestamp(), inputActive: active);
    public void LostFocus()
    {
        exclusiveStart?.Cancel();
        Tick(Stopwatch.GetTimestamp(), pause: true, lostFocus: true);
    }

    public void Leave()
    {
        if (playback?.Busy == true) afterReplayMove = "select";
        else if (pending == null) Stop("select");
    }

    private void RecordAttempt(bool failed)
    {
        if (session?.AttemptTimeMs(failed) is int ms)
            catalog.History.RecordAttempt(SongHistory.Identity(current), session.Chart.Keys, ms, failed);
    }

    private void Stop(string state) => Submit(state, async token =>
    {
        if (session != null)
        {
            if (state == "results") await session.StopForResultsAsync(FailureMotion).ConfigureAwait(false);
            else await session.StopAsync(paused: state == "paused").ConfigureAwait(false);
        }
        if (state == "results")
        {
            failedReplay = null;
            saveWarning = "";
            completed = null;
            if (session is { CanRecord: true, Judge.Failed: false } s)
            {
                string key = SongHistory.Identity(current);
                string? id = null;
                var result = s.Judge.Result;
                long played = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                try
                {
                    if (s.Recording is { Overflowed: false } recording)
                        id = traces.Save(key, current.Metadata.Format, s.Chart.Keys, s.Plan.OffsetMs,
                            s.Profile, s.Mods, recording.Inputs,
                            new(s.Judge.Score, result.MaxCombo, SongCatalog.Title(current.Metadata), current.Metadata.Difficulty)
                            { O2JamScore = s.Judge.O2?.Score }, played);
                    else saveWarning = ReplayLimit;
                }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException
                    or System.Text.Json.JsonException or System.IO.InvalidDataException)
                {
                    saveWarning = Runtime.FailureReason.Describe(ex);
                }
                float[]? ssr = null;
                if (s.Chart.Keys is 4 or 7)
                {
                    try
                    {
                        (roundPattern, ssr) = PatternHistory.Evaluate(s.Chart, s.Mods, result.Accuracy,
                            patternCalculator, ratingCalculator, token, roundPattern);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
                    { /* Optional analysis must never discard a completed score. */ }
                }
                completed = new(key, s.Judge.Score, result.Accuracy, result.MaxCombo,
                    played, string.Join(" ", s.Mods.DisplayLabels))
                {
                    Configuration = YokkoNeko.Core.Mods.ManiaModConfigurationCodec.Capture(s.Mods),
                    DanClear = s.Dan is { } attempt && attempt.Passed(s.Judge) ? attempt.Challenge.Rules.ClearKey : null,
                    DanSongs = DanSongHistory.Capture(s.Judge, s.Dan),
                    O2JamScore = s.Judge.O2?.Score,
                    Judgement = s.Profile, JudgementLabel = s.Judge.Rules.Label,
                    JudgementFingerprint = s.Judge.Rules.Fingerprint, ReplayId = id,
                    Fingerprint = s.Mods.Fingerprint, Keys = s.Chart.Keys, DurationMs = (int)Math.Round(s.PlayedMs),
                    Pattern = roundPattern?.Primary, HoldRatio = roundPattern?.HoldRatio ?? 0,
                    Ssr515 = ssr, FixedRate = s.Mods.HasDynamicRate ? null : s.Mods.PlaybackRate,
                    ThumbRevision = s.Chart.Keys == 7 ? LocalScore.SharedThumbRevision : 0,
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
        race?.Dispose();
        race = null;
        patternCalculator = null;
        roundPattern = null;
        session = null;
        Videos?.Dispose();
        Videos = null;
        files?.Dispose();
        files = null;
    }

    private void Submit(string next, Func<CancellationToken, Task> action, bool skipping = false)
    {
        if (pending != null) throw new InvalidOperationException("issue.round.busy");
        Broadcast?.Transition(next, Live);
        if (next == "results" && FailureMotion && session?.OutOfHealth == true && Live is { } final)
            field?.FreezeFailure(final);
        if (playback?.Busy != true) playback = null;
        driver?.Dispose();
        driver = null;
        destination = next;
        if (next == "playing" && session!.MayOpenExclusive)
            exclusiveStart = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var token = exclusiveStart?.Token ?? lifetime.Token;
        // A focus cancellation must still let the session initialize the
        // paused chart. Only scene teardown can cancel scheduling altogether.
        pending = Task.Run(async () =>
        {
            if (session != null) await session.Outro.FinishAsync().ConfigureAwait(false);
            await action(token).ConfigureAwait(false);
        }, lifetime.Token);
        SetProcess(true);
        EmitSignal(SignalName.StateChanged, playback != null ? "seeking" : skipping ? "skipping" : "loading", "");
    }

    internal void InputAt(long at, int lane, bool down) => Tick(at, lane, down);

    private void Tick(long at, int lane = -1, bool down = false, bool pause = false, bool lostFocus = false,
        bool? inputActive = null)
    {
        if (driver == null || destination != "playing") return;
        try
        {
            bool paused = false;
            if (inputActive is bool active) driver.SetInputActive(active, at);
            else if (pause) paused = driver.TryPause(at, lostFocus);
            else if (lane >= 0) driver.Input(new(at, lane, down));
            else driver.Update(at);
            if (driver.Interrupted)
            {
                interruption = driver.OutputInterrupted ? "audio.interrupted" : "studio.interrupted";
                Stop("paused");
            }
            else if (driver.Frame.Finished)
            {
                if (session!.Plan.Practice is { Loop: true }) StartPlayback();
                else Stop("results");
            }
            else if (paused) Stop("paused");
        }
        catch (Exception ex)
        {
            playError = Runtime.FailureReason.Describe(ex);
            Stop("error");
        }
    }

    public override void _Process(double delta)
    {
        if (pending == null)
        {
            long now = Stopwatch.GetTimestamp();
            // Submit idle edges at their deadlines before advancing the audio clock to this frame.
            if (Live is { Chart.Bms.Manual: true, AcceptsLaneInput: true }) field?.ReleaseIdleScratch(now);
            Tick(now);
            if (Live is { } frame) Broadcast?.Update(frame, now);
            return;
        }
        if (!pending.IsCompleted) return;
        var failure = pending.Exception is { } fault ? Runtime.FailureReason.Unwrap(fault) : null;
        bool cancelledStart = exclusiveStart?.IsCancellationRequested == true;
        exclusiveStart?.Dispose();
        exclusiveStart = null;
        playback?.Complete();
        if (afterReplayMove is { } next && (failure == null || next == "select"))
        {
            pending = null;
            resuming = false;
            afterReplayMove = null;
            Stop(next);
            return;
        }
        afterReplayMove = null;
        if (cancelledStart && failure is null or IAudioOutputError)
        {
            // Also covers the race where Start succeeded just before focus loss.
            pending = null;
            resuming = false;
            Stop("paused");
            return;
        }
        string error = failure != null ? AudioOutputMessage.Error(failure) : playError;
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
        if (destination is not ("playing" or "replay_paused")) playback = null;
        else if (RunReplayCommand()) return;
        if (destination is "error" or "select") storyImages.Dispose();
        if (destination == "error") Broadcast?.Transition("error", null);
        else if (destination == "paused") Broadcast?.Feed?.ConfirmPause(session?.Dan?.Disqualified == true);
        if (destination == "prepared")
        {
            // GPU upload precedes the audio lead-in. Restarts reuse the field's textures.
            try
            {
                field?.PrepareSkin(prepared.Skin, prepared.Cut, prepared.Layout, prepared.Clearance);
                Storyboard?.Upload(storyImages, session?.Chart.Storyboard, field?.Textures, prepared.Skin?.ImageNames);
            }
            finally
            {
                storyImages.Dispose();
                prepared = default;
            }
            StartPlayback();
            return;
        }
        if (destination is "playing" or "replay_paused")
        {
            try
            {
                if (session!.HasRecordedInput) playback ??= new ReplayTransport(session);
                driver = new(session!, RawInputEnabled ? Keyboard : null,
                    field?.PhysicalKeys(session!.Chart.Keys) ?? [], ShowTiming, field?.Alternate(session!.Chart.Keys) ?? default);
                Broadcast?.Begin(current, driver.Frame, destination == "replay_paused");
            }
            catch (Exception ex)
            {
                playError = Runtime.FailureReason.Describe(ex);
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
            RecordAttempt(true);
            best = session.IsNsv || session.HasCustomAutoplay ? null : PersonalBest.Find(catalog.History.For(SongHistory.Identity(current)), session.Mods.Fingerprint,
                session.Judge.Rules.Fingerprint, current.Metadata.HasScratch ? session.Chart.Keys : null);
            if (completed != null)
            {
                // Wait across frames so immediate replay, profile and result actions see a durable score
                // or an explicit warning. Never block Godot on the disk flush.
                goalReached = new TrainingGoals(catalog.History).Reached(completed);
                catalog.History.Record(completed);
            }
            if (completed != null || DanSongHistory.RecordPractice(catalog.History, current, session.Plan, session.Judge))
            {
                pending = catalog.History.FlushAsync();
                destination = "scored";
                return;
            }
        }
        if (destination == "scored") destination = "results";
        SetProcess(destination == "playing");
        if (interruption != null && destination == "paused") error = interruption;
        interruption = null;
        EmitSignal(SignalName.StateChanged, destination, error);
    }

    private Task<string>? failedReplay;
    internal Task<string>? SaveFailure()
    {
        if (pending != null || destination != "results" ||
            session is not { CanRecord: true, Judge.Failed: true, Recording.Overflowed: false } s) return null;
        if (failedReplay is { IsFaulted: false }) return failedReplay;
        var inputs = s.Recording.Snapshot();
        var source = current;
        var profile = s.Profile;
        var mods = s.Mods;
        int keys = s.Chart.Keys, offset = s.Plan.OffsetMs;
        double end = s.Judge.TimeMs;
        var summary = new YokkoNeko.Import.Replays.ReplaySummary(s.Judge.Score, s.Judge.Result.MaxCombo,
            SongCatalog.Title(source.Metadata), source.Metadata.Difficulty) { O2JamScore = s.Judge.O2?.Score };
        var store = traces;
        return failedReplay = Task.Run(() => store.Save(SongHistory.Identity(source), source.Metadata.Format,
            keys, offset, profile, mods, inputs.Span, summary, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), end));
    }

    public Godot.Collections.Dictionary Results()
    {
        var data = RoundResults.Pack(session!, current, chartIndex, LayoutName(),
            best, completed, completed != null ? catalog.History.ScoreError ?? "" : "", saveWarning, Suggestion(session!));
        ResultDan.Attach(data, session!.WholeChart, session.Mods, Preview?.DanEstimator, patternCalculator, session.Difficulty);
        if (failedReplay is { IsCompletedSuccessfully: true }) data["replay"] = failedReplay.Result;
        else data["can_save_failure"] = session is { CanRecord: true, Judge.Failed: true, Recording.Overflowed: false };
        if (Rival is { GuestIssue: not RivalIssue.None } board)
            data["rival_notice"] = ScoreRace.Notice(board.GuestIssue);
        if (completed != null && goalReached > 0 && catalog.History.ScoreError == null)
            data["goal_reached"] = goalReached * 100;
        return data;
    }

    public override void _ExitTree()
    {
        Broadcast?.Transition("select", null);
        driver?.Dispose();
        driver = null;
        Keyboard?.Dispose();
        lifetime.Cancel();
        try { pending?.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { IssueLog.Warn(ex); }
        try
        {
            if (session != null)
            {
                session.Outro.FinishAsync().AsTask().GetAwaiter().GetResult();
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
