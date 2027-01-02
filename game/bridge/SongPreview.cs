using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class SongPreview : Node
{
    [Signal] public delegate void StoppedEventHandler(string error);
    [Signal] public delegate void ProgressReadyEventHandler(int index, Godot.Collections.Dictionary profile);
    [Signal] public delegate void SkillsReadyEventHandler(int index, Godot.Collections.Dictionary profile);
    [Signal] public delegate void PatternReadyEventHandler(int index, Godot.Collections.Array<int[]> lanes,
        byte[] density, PreviewProjection? projection);
    protected MsdCalculator? Calculator { get; set; }
    protected internal IDanEstimator? DanEstimator { get; init; }
    internal RatingCalculator? Ratings { get; init; }
    internal MsdCalculator? PatternCalculator => Calculator;
    internal PressureCalculator? Pressure { get; init; }
    private CancellationTokenSource? pattern;
    private long lastTrackChange, analyzeAfter;
    private PreviewSession player = null!;
    private AudioBridge? audioOwner;
    private MixTrack mix = null!;
    private SongCatalog catalog = null!;
    private ModBridge mods = null!;
    private AudioEngineStartRequest output = null!;
    private (LibraryFile? Audio, double Rate, AudioPitchMode Pitch, double? Frequency, int? StartMs, int Difficulty) current;
    private IndexedChart? listening;
    private bool builtin;
    private byte[] density = [];
    private Task? stopping;
    private (int Index, ManiaModSet? Selection, int? StartMs)? queued;
    private bool exiting;
    private bool ownsOutput;

    public void Bind(AudioBridge audio, SongCatalog songs, ModBridge modSelector, int mode, string device, int hz, int frames)
    {
        audioOwner = audio;
        player = audio.Menu;
        // The initial scan stops the home track through the same queue as subsequent selections.
        ownsOutput = player.Busy || player.HasTrack;
        mix = audio.MixTrack;
        catalog = songs;
        mods = modSelector;
        ConfigureOutput(mode, device, hz, frames);
    }

    public void ConfigureOutput(int mode, string device, int hz, int frames) =>
        output = new("", (AudioBackendKind)mode, device, hz, frames);

    public void Listen(int index) => ListenFrom(index, null, null);

    internal void ListenFrom(int index, ManiaModSet? selection, int? startMs)
    {
        pattern?.Cancel();
        if (stopping != null)
        {
            queued = (index, selection, startMs);
            return;
        }
        var chart = catalog.Selected(index);
        listening = chart;
        builtin = catalog.ActiveSource() == LibrarySources.BuiltIn;
        density = [];
        var active = selection ?? mods.Active;
        var pitch = active.ChangesAudioPitch ? AudioPitchMode.ScaleWithRate : AudioPitchMode.Preserve;
        var source = TrackFiles.PreviewSource(chart);
        // A bank mix and a silent clock depend on the selected block of a multi-chart file.
        var next = (source, active.PlaybackRate, pitch, active.FixedAudioFrequencyScale, startMs,
            source == chart.File ? chart.Metadata.DifficultyIndex : 0);
        analyzeAfter = 0;
        if (ownsOutput && current == next && player.Failure == null) return;
        // Consecutive sections share a decoder lease, including extracted archives.
        if (startMs is int cue && ownsOutput && current.StartMs.HasValue &&
            (current with { StartMs = cue }) == next && player.HasTrack && player.Failure == null &&
            !player.Paused && cue < player.Duration)
        {
            current = next;
            player.Seek(cue / player.Duration);
            return;
        }
        // Keep audio responsive. While skipping tracks, give the next selection
        // a chance to cancel the full lane, progress and skill analysis.
        long now = System.Environment.TickCount64;
        if (lastTrackChange != 0 && now - lastTrackChange < 450)
            analyzeAfter = now + 220;
        lastTrackChange = now;
        current = next;
        ownsOutput = true;
        var target = output;
        var render = mix;
        player.Start(token =>
        {
            var (path, files, virtualMs) = TrackFiles.OpenPreview(chart, render, token);
            try
            {
                var request = target with
                {
                    AudioPath = path,
                    VirtualDurationMs = virtualMs,
                    StartMilliseconds = startMs ?? TrackFiles.PreviewStart(chart, virtualMs),
                    PlaybackRate = active.PlaybackRate, PitchMode = pitch, FixedFrequencyScale = active.FixedAudioFrequencyScale
                };
                return (request, files);
            }
            catch { files.Dispose(); throw; }
        });
    }

    public async void RequestPattern(int index, double duration)
    {
        pattern?.Cancel();
        using var request = new CancellationTokenSource();
        pattern = request;
        var chart = catalog.Selected(index);
        var configured = mods.Active;
        var active = mods.ForChart(index);
        bool autoScratch = catalog.AutoScratch;
        var ratings = catalog.Stars;
        bool Current() => !request.IsCancellationRequested && ratings == catalog.Stars &&
            active.Equals(mods.ForChart(index)) && autoScratch == catalog.AutoScratch;
        try
        {
            long wait = analyzeAfter - System.Environment.TickCount64;
            if (wait > 0) await Task.Delay((int)wait, request.Token);
            request.Token.ThrowIfCancellationRequested();
            var calculator = Calculator;
            var analysis = await Task.Run(() =>
            {
                if (!ratings.Matches(ratings.Algorithm, configured, autoScratch))
                    return PreviewAnalysis.Build(PlayFiles.ReadNotes(chart, request.Token, autoScratch), active,
                        duration * 1000, calculator, request.Token, ratings.Algorithm, estimator: DanEstimator);
                return ratings.AnalyzePreview(index, duration * 1000, request.Token, active != configured, DanEstimator);
            }, request.Token);
            if (!Current()) return;
            var (data, _, profile, dan, _) = analysis;
            if (analysis.Progress is { } progress)
            {
                var rests = new Godot.Collections.Array<Vector2I>();
                foreach (var rest in progress.Rests) rests.Add(new(rest.StartMs, rest.EndMs));
                EmitSignal(SignalName.ProgressReady, index, new Godot.Collections.Dictionary
                {
                    ["duration"] = progress.DurationMs / 1000, ["press"] = progress.Press, ["release"] = progress.Release,
                    ["rests_ms"] = rests,
                    ["chords"] = progress.ChordPress, ["bpm"] = progress.Bpm,
                    ["low"] = progress.LowSpeed, ["high"] = progress.HighSpeed, ["zoom"] = progress.IncludesZoom,
                    ["jumps"] = progress.JumpCounts, ["first_jump_ms"] = progress.FirstJumpMs
                });
            }
            if (request.IsCancellationRequested) return;
            var lanes = new Godot.Collections.Array<int[]>();
            foreach (var lane in data.Lanes) lanes.Add(lane);
            Variant projection = analysis.Scroll is { } scroll
                ? new PreviewProjection { Scroll = scroll } : default(Variant);
            density = data.Density;
            EmitSignal(SignalName.PatternReady, index, lanes, data.Density, projection);
            if (!Current()) return;
            int keys = chart.Metadata.Keys ?? analysis.Scroll?.Keys ?? data.Lanes.Length;
            var resolve = analysis.ResolveDan;
            EmitSignal(SignalName.SkillsReady, index, Profile(profile, dan, keys, resolve != null));
            if (resolve == null || !Current()) return;
            try
            {
                dan = await Task.Run(() => resolve(request.Token), request.Token);
            }
            catch (Exception ex) when (!request.IsCancellationRequested)
            {
                // A failed estimator must not hide the already displayed radar.
                IssueLog.Warn(ex);
            }
            if (Current()) EmitSignal(SignalName.SkillsReady, index, Profile(profile, dan, keys));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (request.IsCancellationRequested) return;
            IssueLog.Warn(ex);
            EmitSignal(SignalName.SkillsReady, index, new Godot.Collections.Dictionary());
        }
        finally { if (pattern == request) pattern = null; }
    }

    private static Godot.Collections.Dictionary Profile(ChartPattern pattern, DanEstimate dan, int keys, bool pending = false)
    {
        // These are MinaCalc skillset names, not translation keys.
        string Label(PatternSkill skill) => SkillStats.NameFor(skill, keys);
        if (pattern.Primary == PatternSkill.None) return new();
        var skills = new Godot.Collections.Dictionary();
        if (pattern.Msd is { } values)
            for (int i = 1; i < values.Length; i++) skills[Label((PatternSkill)i)] = values[i];
        return new()
        {
            ["keys"] = keys, ["primary"] = Label(pattern.Primary), ["secondary"] = Label(pattern.Secondary),
            ["ln"] = pattern.HoldRatio, ["msd"] = pattern.Msd?[0] ?? 0, ["skills"] = skills,
            ["reform"] = dan.Reform ?? "", ["dan_pending"] = pending,
            ["mixed_route"] = dan.MixedRoute ?? "", ["dan_numeric"] = dan.Numeric is double value ? Variant.From(value) : default,
            ["regular"] = dan.Regular ?? "", ["ln_dan"] = dan.LongNote ?? ""
        };
    }

    public bool Measuring => audioOwner?.Measuring == true;
    public bool ExclusivePreview() => output?.PreferredBackend == AudioBackendKind.WasapiExclusive;
    public void Toggle() => player.Toggle();
    public void Seek(double fraction) => player.Seek(fraction);
    public bool Busy() => stopping != null || player.Busy;
    public bool Paused() => player.Paused;
    public double Duration() => ownsOutput ? player.Duration / 1000 : 0;
    public double Position() => ownsOutput ? player.Position / 1000 : 0;
    public string ErrorMessage() => AudioOutputMessage.Error(player.Failure);

    internal (IndexedChart Chart, bool Builtin, byte[] Density)? TakeForHome()
    {
        if (!ownsOutput || stopping != null || listening == null || PlayFiles.IsVirtual(listening) || player.Failure != null ||
            (!player.Busy && player.Duration <= 0)) return null;
        InvalidateSelection();
        DanEstimator?.ReleaseResources();
        ownsOutput = false;
        audioOwner!.FollowPreview();
        var track = (listening, builtin, density);
        current = default;
        lastTrackChange = analyzeAfter = 0;
        listening = null;
        density = [];
        return track;
    }

    // Chart IDs are local to a snapshot. Keep the audio running until Listen
    // compares the newly selected source, but never reuse the old queued ID.
    public void InvalidateSelection()
    {
        queued = null;
        pattern?.Cancel();
    }

    public bool StopPreview()
    {
        InvalidateSelection();
        DanEstimator?.ReleaseResources();
        if (!ownsOutput) return false;
        if (stopping == null) Stop();
        return true;
    }

    private async void Stop()
    {
        current = default;
        lastTrackChange = analyzeAfter = 0;
        listening = null;
        density = [];
        string error = "";
        stopping = player.StopAsync();
        // Always report completion after the caller has subscribed to Stopped.
        await Task.Yield();
        try { await stopping; }
        catch (Exception ex) { error = Runtime.FailureReason.Describe(ex); }
        if (exiting) return;
        ownsOutput = error.Length > 0;
        stopping = null;
        if (queued is { } request && error.Length == 0)
        {
            queued = null;
            ListenFrom(request.Index, request.Selection, request.StartMs);
        }
        EmitSignal(SignalName.Stopped, error);
    }

    public override void _ExitTree()
    {
        exiting = true;
        pattern?.Cancel();
        DanEstimator?.Dispose();
        if (!ownsOutput) return;
        try { (stopping ?? player.StopAsync()).GetAwaiter().GetResult(); }
        catch (Exception ex) { IssueLog.Warn(ex); }
    }
}
