using System.Runtime.CompilerServices;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

// Calling thread owns judgement. While a transport command is pending the view does not tick.
public sealed class PlaySession
{
    public const int DefaultLeadMs = 1500;
    private readonly AudioSession audio;
    private readonly AudioEngineStartRequest track;
    private ReplayCursor? cursor;
    private ModelLaneInput? model;
    private double? partialEnd;
    public MissMap.Section? ReviewTarget { get; private set; }
    internal PlayKeyHistory Keys { get; } = new();
    internal PracticeRun Run { get; private set; } = new();
    public PracticeStats PracticeStats => Run.Read(this);
    public ReplayPresses? ReplayPresses { get; private set; }
    public ReplayOffsets? ReplayOffsets { get; private set; }
    private readonly PlayChart whole;
    private double baseRate;
    private double RateAt(double speed) => Math.Clamp(baseRate * speed,
        AudioEngineStartRequest.MinRate, AudioEngineStartRequest.MaxRate);
    private double TransportRate => RateAt(EffectiveReplaySpeed);
    public int TrackEndMs => whole.EndMs;
    public PlayChart WholeChart => whole;
    public ReadOnlyMemory<byte> NoteDensity { get; }
    public RoundDan? DanMeter { get; private set; }
    public void PrepareDanMeter(IDanEstimator? estimator, MsdCalculator? calculator, CancellationToken token)
    {
        if (DanMeter != null) return;
        DanMeter = new(default, NoteDensity, whole.EndMs);
        var estimate = RoundDan.Estimate(whole, Mods, estimator, calculator, Difficulty, token);
        DanMeter = DanMeter with { Map = estimate };
    }

    public TrainingCurve? Curve { get; private set; }
    public void PrepareCurve(PressureCalculator? calculator, Func<PlayChart, MissMap.Section[]?>? history,
        CancellationToken token) =>
        Curve ??= TrainingCurve.Build(whole, Mods, NoteDensity, calculator, history, token);
    public int Retries { get; private set; }
    public int RegripMask
    {
        get
        {
            if (HasRecordedInput || HasCustomAutoplay || Judge == null) return 0;
            int mask = 0;
            for (int lane = 0; lane < Chart.Keys; lane++)
                if (Judge.NeedsRegrip(lane)) mask |= 1 << lane;
            return mask;
        }
    }
    // A final release may fall after the last note, but never seek beyond playback.
    public double ReplayEndMs => Math.Max(0, partialEnd ?? Math.Max(whole.EndMs,
        Math.Min(FinishMs, cursor?.Timeline.LastFrameMs ?? 0)));
    public ChartDifficulty Difficulty { get; }
    public RoundPlan Plan { get; private set; }
    private bool mixedOffsets;
    public int? SuggestedSongMs => !HasRecordedInput && !HasCustomAutoplay && !mixedOffsets &&
        Judge?.Analysis is { Hits: >= 12, MedianMs: not 0 } analysis
        ? RoundPlan.ClampSong(Plan.SongMs + analysis.MedianMs) : null;
    public bool CanReview => !HasRecordedInput && !HasCustomAutoplay && Plan.Practice == null;
    public bool IsNsv { get; }
    public bool IsPractice => Plan.Practice != null || Mods.Drill.HasValue || IsNsv;
    public bool CanRecord => !HasRecordedInput && !HasCustomAutoplay && !IsPractice;
    public int? AttemptTimeMs(bool failed) =>
        CanRecord && Plan.Dan == null && Chart.Keys is 4 or 7 && Judge.Failed == failed &&
        double.IsFinite(Judge.TimeMs) && Judge.TimeMs >= Chart.StartMs
            ? (int)Math.Clamp(Judge.TimeMs, 0, Math.Max(0, Chart.EndMs)) : null;

    public RoundRecording? Recording { get; private set; }
    public double PlayedMs { get; private set; }
    public double ReplaySpeed { get; private set; } = 1;
    private bool replayBoost;
    internal double EffectiveReplaySpeed => ReplayTransport.Multiplier(ReplaySpeed, replayBoost);
    internal bool ReplayPlaying => audio.HasTrack;
    internal bool CanChangeReplayRate => audio.Rate != null;
    public PlayReplay? Replay { get; private set; }
    internal ReplayTimeline PlaybackFrames => cursor?.Timeline ?? throw new InvalidOperationException("issue.round.replay");
    public ReadOnlyMemory<byte> ReplayDensity => cursor?.Density ?? default;
    public bool HasRecordedInput => Replay != null || Mods.IsAutomation;
    public bool HasCustomAutoplay => model != null;
    public bool AcceptsLaneInput => !HasRecordedInput && model == null;
    private bool PreferManualExclusive => track.PreferExclusive && !HasRecordedInput;
    public bool MayOpenExclusive => track.PreferredBackend == AudioBackendKind.WasapiExclusive || PreferManualExclusive;
    public double PausedTimeMs => Judge != null && double.IsFinite(Judge.TimeMs) ? Judge.TimeMs : Plan.Practice?.StartMs ?? 0;
    private MutedTrack? muted;
    private bool rebuilding;
    public PlayChart Chart { get; private set; }
    public ScrollView Scroll { get; private set; }
    public StoryboardPlayer? Storyboard { get; }
    private bool Passing => Judge.Health.Value >= .5;
    public ManiaModSet Mods { get; }
    public JudgementProfile Profile { get; }
    public Judgement Judge { get; private set; } = null!;
    public DanAttempt? Dan { get; private set; }
    public double Rate { get; private set; }
    public int Pauses { get; private set; }
    public bool ExitOnPause => !HasRecordedInput && Plan.Dan == null &&
        (Plan.NoPause ?? JudgementRequest.DefaultNoPause(Profile.Family));
    public int PausesLeft => ExitOnPause ? 0 : !HasRecordedInput && Mods.Contains(ManiaModId.NoPause)
        ? Mods.NoPauseAllowedPauses - Pauses : int.MaxValue;
    public double PositionMs { get; private set; }
    internal int ResumeLeadMs { get; private set; }
    private double? countdownTargetMs;
    public double CountdownMs => countdownTargetMs is double target ? Math.Max(0, target - PositionMs) / Rate : 0;
    internal bool IntroAllowed { get; private set; }
    public bool Finished => Judge.Failed || partialEnd is double end && PositionMs >= end ||
        Judge.Result.Count == Judge.Total && PositionMs >= FinishMs;
    private double trackDurationMs;
    private double FinishMs => PlayEnding.At(Chart, whole.EndMs, Plan, Mods.IsCinema, trackDurationMs, Rate);
    private bool restoring;
    private int regrip;
    private SkinSoundBank? sounds;
    private ChartSoundBank? chartSounds;
    private ChartSlices? slices;
    private readonly HashSet<HitSample>? stackSamples;
    internal LaneFeedback Feedback { get; } = new();
    public double LastPressHit(int lane) => Feedback[lane].HitMs;
    internal ITimestampedPreparedAudioSamplePlayback? SampleTelemetry =>
        audio.Samples is ITimestampedPreparedAudioSamplePlayback { SupportsSampleTriggerTelemetry: true } sink ? sink : null;

    public async Task PrepareSoundsAsync(SkinSession? skins, PreparedSkin? skin, CancellationToken token,
        string[]? paths = null, bool musicRendered = false)
    {
        if (audio.Samples is not { } output) return;
        bool hasSkinSounds = skins != null && skin != null && skin.PackageId != Guid.Empty && !Mods.IsCinema;
        if (hasSkinSounds) InputWarmup.PrepareSkin(output);
        if (paths != null && whole.Samples.Slices.Length > 0)
            slices ??= new ChartSlices(whole, paths, musicRendered);
        var wholePaths = slices?.WholePaths ?? paths;
        var bank = hasSkinSounds
            ? await skins!.BindSoundsAsync(skin!, output, token, wholePaths).ConfigureAwait(false) : null;
        bool hasChartSounds = paths != null && paths.Any(p => p.Length > 0);
        if (bank == null && (sounds != null || hasChartSounds))
            await output.PrepareSamplesAsync(wholePaths?.Where(p => p.Length > 0).ToArray() ?? [], token).ConfigureAwait(false);
        sounds = bank;
        if (hasChartSounds)
        {
            if (slices != null) await slices.BindAsync(output, token).ConfigureAwait(false);
            if (chartSounds != null) chartSounds.Rebind(wholePaths!);
            else chartSounds = new(output, musicRendered ? whole.Samples with { Cues = [] } : whole.Samples, wholePaths!, slices);
        }
        if (sounds != null && Judge != null) RestoreHoldSounds(sounds);
    }

    private void RestoreHoldSounds(SkinSoundBank bank)
    {
        for (int lane = 0; lane < Chart.Keys; lane++)
        {
            if (!Judge.Holding(lane)) continue;
            var notes = Chart.Lane(lane);
            int first = notes.Length - Judge.Remaining(lane).Length;
            for (int i = first; i < notes.Length && notes[i].StartMs <= Judge.TimeMs; i++)
                if (notes[i].EndMs > Judge.TimeMs && (i < Judge.HeldEndIndex(lane) || Judge.HeldAhead(lane, i)))
                    bank.BeginHold(notes[i], Chart.Timing.SamplePointAt(notes[i].StartMs));
        }
    }

    public async ValueTask ReleaseSoundsAsync()
    {
        if (sounds != null) await sounds.ReleaseAsync().ConfigureAwait(false);
        else if (chartSounds != null) await audio.Samples!.PrepareSamplesAsync([]).ConfigureAwait(false);
        sounds = null;
        chartSounds = null;
        slices = null;
    }

    public PlaySession(PlayChart chart, AudioSession audio, AudioEngineStartRequest track, ManiaModSet? mods = null,
        JudgementProfile? profile = null, PlayReplay? replay = null, RoundPlan? plan = null,
        ChartDifficulty? preparedDifficulty = null, PlayChart? preparedChart = null, MsdCalculator? calculator = null,
        CancellationToken token = default,
        Func<PlayChart, ManiaModSet, CancellationToken, PlayInput[]?>? modelSource = null)
    {
        this.audio = audio;
        this.track = track;
        replay?.ValidateKeys(chart.Keys);
        Replay = replay;
        var dan = replay == null ? plan?.Dan : null;
        Mods = replay?.Mods ?? (dan == null ? mods ?? ManiaModSet.Empty : dan.Rules.ResolveMods(dan.Mods));
        Profile = (replay?.Profile ?? dan?.Rules.Profile ?? profile ?? JudgementProfile.Default).ForChart(chart.HasMines);
        InputWarmup.Prepare(Profile);
        Plan = plan ?? new();
        // Course attempts resolve their own allowed Mods. A local tag can opt
        // a chart into NSV practice, never make a real SV chart scoreable.
        IsNsv = dan == null && chart.ScrollProfile.SuppressedBy(Mods, Plan.MarkedSv);
        if (Plan.Practice != null && HasRecordedInput) throw new InvalidOperationException("issue.round.practice");
        var playable = replay == null ? preparedChart ?? ManiaBeatmapModTransformer.Apply(chart, Mods)
            : ManiaBeatmapModTransformer.Apply(chart, Mods, replay.LaneMap);
        whole = playable.ForJudgement(Profile);
        // The last tap belongs in the last half-open bin. Keep just the small
        // full-song profile across retries, practice slices and repeat pauses.
        NoteDensity = ChartPreview.Build(whole, whole.EndMs + 1d, includeTimes: false).Density;
        Chart = Plan.Practice?.Slice(whole) ?? whole;
        // A replay supplies its own Mods. Never reuse the live selection's rating for it.
        Difficulty = replay == null && preparedDifficulty is { } prepared
            ? prepared : ChartDifficulty.Calculate(whole, Mods, algorithm: Plan.Stars, calculator: calculator);
        if (modelSource != null && !HasRecordedInput && dan == null && !IsPractice)
        {
            var generated = modelSource(Chart, Mods, token);
            token.ThrowIfCancellationRequested();
            model = new(generated ?? ManiaBeatmapModTransformer.AutoInputs(Chart, Mods, Profile));
        }
        if (CanReview) Recording = new(whole);
        if (InputWarmup.First<PlaySession>())
            InputWarmup.Compile(ApplyInput, PlayHit, PlayStackHits);
        if (Recording != null && InputWarmup.First<RoundRecording>())
            InputWarmup.Compile(Recording.Add);
        if (Chart.Storyboard is { } board) Storyboard = new(board);
        if (whole.HasStacks) stackSamples = new(whole.MaxStackSize);
        Scroll = new(Chart, Mods.Contains(ManiaModId.ConstantSpeed));
        if (replay != null)
        {
            if (replay.StoppedAtMs is double stop)
                partialEnd = Math.Clamp(stop, -60000, whole.EndMs + 60000d);
            ReplayPresses = new(Chart, replay, partialEnd);
            ReplayOffsets = ReplayStudy.IndexOffsets(Chart, replay, Profile, token);
        }
        if (HasRecordedInput)
        {
            var frames = replay?.Timeline(chart.ReplayOffsetMs) ??
                new ReplayTimeline(ManiaBeatmapModTransformer.AutoInputs(Chart, Mods, Profile));
            cursor = new(frames, whole.EndMs);
        }
        if (Mods.HasDynamicRate && audio.Rate == null) throw new NotSupportedException("issue.round.rate");
        ConfigureMix(Plan);
    }

    // A completed score can move the next attempt to a different personal goal.
    public void SetPersonalTarget(double? target)
    {
        if (audio.HasTrack) throw new InvalidOperationException("issue.round.busy");
        if (Plan.PersonalTarget != target) Plan = Plan with { PersonalTarget = target };
    }

    public void SetPausedMix(int music, int hits)
    {
        if (audio.HasTrack) throw new InvalidOperationException("issue.round.retune");
        var next = Plan with { MusicPercent = Math.Clamp(music, 0, 100), HitPercent = Math.Clamp(hits, 0, 100) };
        ConfigureMix(next);
        Plan = next;
    }

    private void ConfigureMix(RoundPlan plan)
    {
        if (Mods.Contains(ManiaModId.Muted) || plan.MusicPercent != 100 || plan.HitPercent != 100)
            muted ??= new(audio.Mix ?? throw new NotSupportedException("issue.round.mixing"), Mods);
        else
            muted = null;
    }

    public bool TryReviewMoment(int at, out MissMap.Section section)
    {
        section = default;
        if (Plan.Practice != null || Mods.IsAutomation || Judge.Analysis == null) return false;
        // Snap an empty stretch of the graph to a real sample. This also avoids
        // starting an empty loop in a long break or beyond a partial replay.
        var samples = Judge.Analysis.Timeline.Samples();
        if (samples.Length < 2) return false;
        int target = samples[1].At;
        for (int i = 2; i < samples.Length; i++)
            if (Math.Abs((long)samples[i].At - at) < Math.Abs((long)target - at)) target = samples[i].At;
        target = Math.Clamp(target, 0, Math.Max(0, whole.EndMs));
        section = new(target, target, 1);
        return true;
    }

    // Reuse the stopped, already transformed chart. In particular, do not roll a new
    // shuffle or remap the columns of an imported replay when switching to practice.
    public Task ReviewSectionAsync(Core.ChartFormat format, string identity, MissMap.Section section,
        bool practice, CancellationToken token, RoundPlan? playerPlan = null)
    {
        if (audio.HasTrack || Plan.Practice != null || Mods.IsAutomation || section.Count <= 0)
            throw new InvalidOperationException("issue.round.section");
        token.ThrowIfCancellationRequested();
        int from = Math.Max(0, section.FirstMs - 3000);
        if (practice)
        {
            ReviewTarget = null;
            Replay = null;
            cursor = null;
            partialEnd = null;
            ReplayPresses = null;
            ReplayOffsets = null;
            ReplaySpeed = 1;
            // Playback honours the recording's offset. Live practice uses this
            // player's device and chart calibration and can be retuned normally.
            var offsets = playerPlan ?? Plan;
            Plan = Plan with { RecordedOffset = null, GlobalMs = offsets.GlobalMs, SongMs = offsets.SongMs,
                StableMs = offsets.StableMs, VisualMs = offsets.VisualMs };
            SetPractice(new(from, Math.Min(whole.EndMs + 1, section.LastMs + 2501), true));
            return StartAsync(false, token);
        }
        if (Replay == null)
        {
            if (Recording is not { Overflowed: false } take) throw new InvalidOperationException("issue.round.incomplete");
            partialEnd = Judge.Failed ? Judge.TimeMs : null;
            Replay = new(format, identity, "", whole.Keys, Profile, Mods, take.Inputs, local: true);
            Recording = null;
            cursor = new(Replay.Timeline(whole.ReplayOffsetMs), whole.EndMs);
            ReplayPresses = new(whole, Replay, partialEnd);
            ReplayOffsets = Judge.Timings?.Offsets is { } offsets ? new(offsets) : null;
        }
        ReviewTarget = section;
        return SeekReplayAsync(from, token);
    }

    // Called while stopped. Reuse the already decoded media but restart with fresh rules and cursors.
    public void SetPractice(PracticeRange range)
    {
        if (HasRecordedInput) throw new InvalidOperationException("issue.round.practice");
        var slice = range.Slice(whole);
        model = null;
        Scroll = new(slice, Mods.Contains(ManiaModId.ConstantSpeed));
        Chart = slice;
        Run = new();
        Retries = 0;
        Recording = null;
        Plan = Plan with { Practice = range };
    }

    public void SetReplaySpeed(double speed, bool boost = false)
    {
        if (!HasRecordedInput || !double.IsFinite(speed) || speed is < ReplayTransport.MinSpeed or > ReplayTransport.MaxSpeed)
            throw new ArgumentOutOfRangeException(nameof(speed), !HasRecordedInput ? "issue.round.replay" :
                Core.Issue.With("issue.audio.rate", $"{ReplayTransport.MinSpeed}", $"{ReplayTransport.MaxSpeed}"));
        if (ReplaySpeed == speed && replayBoost == boost) return;
        double rate = RateAt(ReplayTransport.Multiplier(speed, boost));
        if (audio.HasTrack && rate != Rate)
            (audio.Rate ?? throw new InvalidOperationException("issue.round.rate")).SetPlaybackRate(rate);
        ReplaySpeed = speed;
        replayBoost = boost;
        Rate = rate;
    }

    // Change the inverse audio seek on the next start. Earlier inputs are already
    // in chart time and must never be shifted or judged again.
    public void SetOffsets(int global, int song, int stable, int visual)
    {
        if (HasRecordedInput || Plan.RecordedOffset != null || audio.HasTrack)
            throw new InvalidOperationException("issue.round.offset");
        var updated = Plan with { GlobalMs = global, SongMs = song, StableMs = stable, VisualMs = visual };
        if (updated.OffsetMs != Plan.OffsetMs)
        {
            if (Judge?.Analysis?.Hits > 0) mixedOffsets = true;
            chartSounds?.SeekCues(Math.Max(Plan.Practice?.StartMs ?? int.MinValue, PausedTimeMs + updated.OffsetMs));
        }
        Plan = updated;
    }

    internal void AdjustSong(int delta)
    {
        if (HasRecordedInput || Plan.RecordedOffset != null) return;
        int next = RoundPlan.ClampSong(Plan.SongMs + delta);
        if (next == Plan.SongMs) return;
        if (Judge.Analysis?.Hits > 0) mixedOffsets = true;
        // Tick already clamps the judgement clock to its previous position.
        Plan = Plan with { SongMs = next };
    }

    private void ResetRound(bool skipIntro, double countInMs)
    {
        mixedOffsets = false;
        Dan = CanRecord && Plan.Dan is { } dan
            ? skipIntro && Dan != null ? Dan : new DanAttempt(dan) : null;
        var songs = Plan.Dan?.Songs ?? Plan.DanSongs;
        var breakdown = Dan?.Breakdown ?? (Plan.Practice == null && !Mods.Drill.HasValue && songs.Length > 1
            ? new DanSongScores(songs) : null);
        Judge = new(Chart, Mods, Profile, Replay?.StableClock(Chart.ReplayOffsetMs) ?? default,
            Dan?.Challenge.Run?.Gauge)
            { Analysis = new(Chart.StartMs, Chart.EndMs) { DanSongs = breakdown }, Timings = new(Chart), ContinueAfterFailure = Replay != null && partialEnd == null,
              Misses = Plan.Practice == null && !Mods.IsAutomation ? new(Chart.EndMs) : null,
              NoteJudged = Profile.Family == JudgeFamily.Bms ? OnBmsJudgement : null,
              MistakeAt = Storyboard is { Board.Bga.HasPoor: true } effects ? effects.Miss : null };
        Recording?.Reset();
        sounds?.StopHolds(true);
        if (!skipIntro)
        {
            PlayedMs = 0;
            Pauses = 0;
        }
        Feedback.Reset();
        cursor?.Reset();
        model?.Reset();
        chartSounds?.Restart(Plan.Practice?.StartMs ?? int.MinValue);
        Storyboard?.Reset();
        baseRate = Mods.PlaybackRateAt(Plan.Practice?.StartMs ?? whole.StartMs, whole.StartMs, whole.EndMs);
        Keys.Reset(baseRate);
        Judge.Timings!.PlaybackRate = baseRate;
        IntroAllowed = !skipIntro && Plan.Practice?.CountdownTargetMs == null && !Mods.IsCinema && countInMs <= 0;
    }

    // Only the stopped owner can move the transport. Replay the prefix through the
    // real judge, including pause re-grips, without firing historical samples.
    public Task SeekReplayAsync(double positionMs, CancellationToken token)
    {
        PositionReplay(Math.Max(0, positionMs), token);
        return StartAsync(true, token, resumeLeadMs: 0);
    }

    internal void PositionReplay(double positionMs, CancellationToken token)
    {
        if (cursor == null || audio.HasTrack || !double.IsFinite(positionMs))
            throw new InvalidOperationException("issue.round.seek");
        token.ThrowIfCancellationRequested();
        ResetRound(false, 0);
        IntroAllowed = false;
        restoring = false;
        countdownTargetMs = null;
        ResumeLeadMs = 0;
        // A recorded frame may precede audio zero. Ordinary seeks start at zero.
        PositionMs = Math.Min(positionMs, ReplayEndMs);
        rebuilding = true;
        try
        {
            int n = 0;
            while (cursor.TryRead(PositionMs, out var input))
            {
                ApplyInput(input);
                if ((++n & 63) != 0) continue;
                token.ThrowIfCancellationRequested();
                Storyboard?.AdvanceTo(input.TimeMs);
            }
            Judge.Advance(PositionMs);
            Feedback.ObserveHolds(Judge, Keys, Chart.Keys, seeking: true);
            if (stackSamples != null) PlayStackHits(PositionMs);
            Storyboard?.SetPassing(PositionMs, Passing);
            Storyboard?.AdvanceTo(PositionMs);
        }
        finally { rebuilding = false; }
        chartSounds?.SeekCues(PositionMs + Plan.OffsetMs);
        if (sounds != null) RestoreHoldSounds(sounds);
        baseRate = Judge.Adaptive is { } adaptive ? Math.Round(adaptive.CurrentRate, 3) :
            Mods.PlaybackRateAt(PositionMs, whole.StartMs, whole.EndMs);
        SetFeedbackRate(PositionMs, baseRate);
        Rate = TransportRate;
        muted?.Seek(PositionMs, Judge.Result.Combo, Chart.Timing.LastBeat(PositionMs));
    }

    // Initial starts, automatic loops, seeking and resuming don't count as player retries.
    public async Task RetryAsync(CancellationToken token)
    {
        await StartAsync(false, token).ConfigureAwait(false);
        Retries++;
    }

    public async Task StartAsync(bool resume, CancellationToken token, double countInMs = 0,
        int resumeLeadMs = DefaultLeadMs, bool skipIntro = false)
    {
        // A cancelled first open has no accepted audio position to resume yet.
        if (resume && !double.IsFinite(Judge.TimeMs)) resume = false;
        if (!resume)
        {
            if (!skipIntro && !HasRecordedInput) Run.End(this);
            replayBoost = false;
            ResetRound(skipIntro, countInMs);
        }
        restoring = resume;
        regrip = model?.Held ?? 0;
        Rate = TransportRate;
        double? startTargetMs = resume ? Judge.TimeMs : Plan.Practice?.CountdownTargetMs;
        ResumeLeadMs = resume ? Math.Clamp(resumeLeadMs, 0, 10_000) : 0;
        // An immediate resume still seeks to the exact chart time. Rounding
        // the preceding silence up to whole milliseconds isn't a count-in.
        countdownTargetMs = resume && ResumeLeadMs == 0 ? null : startTargetMs;
        double start = 0;
        double lead;
        if (startTargetMs is double target)
        {
            start = target + Plan.OffsetMs;
            // Only the silence before a negative chart position scales with the transport.
            lead = Math.Max(-start, 0) / Rate + (resume ? ResumeLeadMs : DefaultLeadMs);
        }
        else
        {
            (start, lead) = new PlayIntro(Chart, Rate).Opening(Plan, skipIntro);
            if (skipIntro) chartSounds?.SeekCues(start);
        }
        if (!resume && double.IsFinite(countInMs) && countInMs > 0)
        {
            countdownTargetMs ??= 0;
            lead = Math.Max(lead, countInMs);
        }
        var request = track with
        {
            PreferExclusive = PreferManualExclusive,
            StartMilliseconds = Math.Max(start, 0),
            LeadInMilliseconds = (int)Math.Ceiling(Math.Min(AudioEngineStartRequest.MaxLeadInMilliseconds, lead)),
            PlaybackRate = Rate,
            DynamicPlaybackRate = Mods.HasDynamicRate || HasRecordedInput && CanChangeReplayRate,
            PitchMode = Mods.ChangesAudioPitch ? AudioPitchMode.ScaleWithRate : AudioPitchMode.Preserve,
            FixedFrequencyScale = Mods.FixedAudioFrequencyScale
        };
        muted?.Start(resume, Plan);
        try { await audio.PlayAsync(request, token).ConfigureAwait(false); }
        catch { muted?.Restore(); throw; }
        if (!resume && !skipIntro && !HasRecordedInput) Run.Start();
        trackDurationMs = audio.DurationMilliseconds;
        PositionMs = audio.Snapshot.PlaybackTimeMilliseconds - Plan.OffsetMs;
        if (!resume) Advance(-1, false);
    }

    public FailureOutro Outro { get; } = new();
    public bool OutOfHealth => !HasRecordedInput && Judge.Failed && Judge.Health.Failed == Failure.Health;

    public ValueTask StopForResultsAsync(bool motion) => Outro.StopAsync(this, audio, motion && OutOfHealth);

    public async ValueTask StopAsync(bool paused = false)
    {
        if (paused) Dan?.Pause(PausedTimeMs);
        sounds?.StopHolds(false);
        if (replayBoost)
        {
            replayBoost = false;
            Rate = TransportRate;
        }
        try { await audio.StopAsync().ConfigureAwait(false); }
        finally { muted?.Restore(); }
    }

    public bool TryPause(bool focusLost)
    {
        if (focusLost || HasRecordedInput) return true;
        if (PausesLeft == 0) return false;
        Pauses++;
        return true;
    }

    public void Tick(long timestamp, long frequency, int lane = -1, bool down = false)
    {
        if (lane >= 0 && !AcceptsLaneInput) return;
        if (!TryReadClock(out var clock)) throw new InvalidOperationException("issue.round.audio");
        Tick(clock, timestamp, frequency, lane, down);
    }

    // Every edge in a drained batch uses one endpoint observation. Each timestamp
    // still goes through the full rate timeline, including rate changes mid-batch.
    internal bool TryReadClock(out AudioEngineSnapshot snapshot)
    {
        snapshot = audio.Snapshot;
        // Never advance the judge with a stale endpoint. Only a failure reported
        // by the output thread is recoverable here, not decoder or state errors.
        if (snapshot.Status is { IsFaulted: true, BackendErrorStage: > 0,
            ActiveBackend: AudioBackendKind.WasapiExclusive or AudioBackendKind.SharedWasapi })
            return false;
        if (!snapshot.Status.IsRunning || snapshot.Status.IsFaulted)
            throw new InvalidOperationException("issue.round.audio");
        return true;
    }

    internal void Tick(in AudioEngineSnapshot snapshot, long timestamp, long frequency, int lane = -1, bool down = false,
        in SampleCapture capture = default)
    {
        double at = audio.TimeAt(snapshot, timestamp, frequency) - Plan.OffsetMs;
        double previous = Math.Max(PositionMs, restoring ? Judge.TimeMs : Plan.Practice?.StartMs ?? 0);
        PositionMs = Math.Max(PositionMs, partialEnd is double stop ? Math.Min(stop, at) : at);
        if (restoring)
        {
            if (PositionMs < Judge.TimeMs)
            {
                if (lane >= 0) regrip = down ? regrip | (1 << lane) : regrip & ~(1 << lane);
                return;
            }
            if (!HasRecordedInput)
            {
                var resumed = new PlayInput(Judge.TimeMs, 0, false) { RegripCode = regrip + 1 };
                Recording?.Add(resumed);
                Storyboard?.Key(resumed);
                Keys.Resume(Judge.TimeMs, regrip, Chart.Keys);
                Judge.Resume(regrip);
                Feedback.ObserveHolds(Judge, Keys, Chart.Keys);
            }
            restoring = false;
        }
        PlayedMs += Math.Max(0, PositionMs - previous) / Rate;
        Advance(lane, down, capture);
        if (!HasRecordedInput && Finished) Run.End(this);
        // Transport commands stay out of the input event path.
        if (lane >= 0) return;
        if (Plan.Practice is not { } range || PositionMs + Plan.OffsetMs < range.EndMs)
            chartSounds?.Advance(PositionMs + Plan.OffsetMs, Passing);
        muted?.Update(PositionMs, Judge.Result.Combo, Chart.Timing.LastBeat(PositionMs), Rate);
        if (Mods.HasDynamicRate)
        {
            baseRate = Judge.Adaptive is { } adaptive ? Math.Round(adaptive.CurrentRate, 3) :
                Mods.PlaybackRateAt(PositionMs, whole.StartMs, whole.EndMs);
            SetFeedbackRate(PositionMs, baseRate);
            double rate = TransportRate;
            if (rate != Rate)
            {
                audio.Rate!.SetPlaybackRate(rate);
                Rate = rate;
            }
        }
    }

    private void OnBmsJudgement(int lane, Grade grade, double at)
    {
        if (!rebuilding && grade <= Grade.Great) Feedback.Flash(lane, grade, Keys.Time(at));
    }

    private void SetFeedbackRate(double at, double rate)
    {
        Keys.ChangeRate(at, rate);
        Judge.Timings!.PlaybackRate = rate;
    }

    private void Advance(int lane, bool down, in SampleCapture capture = default)
    {
        if (model != null)
        {
            while (model.TryTake(PositionMs, out var edge))
            {
                AdvanceAt(edge.TimeMs, edge.Lane, edge.Down);
                if (Judge.Failed) return;
            }
        }
        AdvanceAt(PositionMs, lane, down, capture);
    }

    private void AdvanceAt(double at, int lane, bool down, in SampleCapture capture = default)
    {
        int count = Judge.Result.Count;
        int combo = Judge.Result.Combo;
        int mines = Judge.TriggeredMines;
        if (cursor != null)
            while (cursor.TryRead(at, out var input)) ApplyInput(input);
        if (HasRecordedInput || lane < 0)
        {
            Judge.Advance(at);
            if (stackSamples != null) PlayStackHits(at);
        }
        else ApplyInput(new(at, lane, down), capture);
        // A timeout can end a hold without an input on that lane.
        if (Chart.HasLongNotes && count != Judge.Result.Count)
            Feedback.ObserveHolds(Judge, Keys, Chart.Keys);
        if (Judge.TriggeredMines != mines) chartSounds?.Mine();
        sounds?.SyncHolds(Judge);
        Storyboard?.SetPassing(at, Passing);
        if (combo >= 20 && Judge.Result.Combo < combo) sounds?.BreakCombo();
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void ApplyInput(PlayInput input, in SampleCapture capture = default)
    {
        Storyboard?.Key(input);
        if (rebuilding && Mods.HasDynamicRate)
            SetFeedbackRate(input.TimeMs, Judge.Adaptive is { } adaptive ? Math.Round(adaptive.CurrentRate, 3) :
                Mods.PlaybackRateAt(input.TimeMs, whole.StartMs, whole.EndMs));
        if (input.RegripCode != 0)
        {
            Judge.Advance(input.TimeMs);
            if (stackSamples != null) PlayStackHits(input.TimeMs);
            Keys.Resume(input.TimeMs, input.RegripCode - 1, Chart.Keys);
            Judge.Resume(input.RegripCode - 1);
            Feedback.ObserveHolds(Judge, Keys, Chart.Keys);
            return;
        }
        Recording?.Add(input);
        int mines = Judge.TriggeredMines;
        var timings = Judge.Timings!;
        int before = timings.Total;
        bool freshPress = input.Down && !Judge.IsDown(input.Lane);
        var hit = Judge.Apply(input);
        if (HasRecordedInput) Storyboard?.SetPassing(input.TimeMs, Passing);
        if (stackSamples != null) PlayStackHits(input.TimeMs, input.Lane, capture);
        if (stackSamples == null || Judge.StackHits(input.Lane).IsEmpty)
        {
            if (hit is { } note) PlayHit(note, input.TimeMs, capture);
            else if (!rebuilding && freshPress && !Judge.Failed && mines == Judge.TriggeredMines && !Judge.Holding(input.Lane))
                chartSounds?.EmptyPress(input.Lane, input.TimeMs, capture,
                    Judge.Rules.Family == JudgeFamily.Bms && Chart.Bms != default ? Chart : null, Judge.EmptySample);
        }
        // The mixer can start the sample while we account for visual feedback.
        Feedback.Record(input, Keys, timings, before, Judge);
    }

    private void PlayStackHits(double at, int lane = -1, in SampleCapture capture = default)
    {
        for (int i = 0; i < Chart.Keys; i++)
        {
            var hits = Judge.StackHits(i);
            if (hits.IsEmpty) continue;
            // Identical hitsounds on a stack share a voice, while different
            // samples and later rows inside a held key still sound separately.
            int row = int.MinValue;
            foreach (ref readonly var note in hits)
            {
                if (note.StartMs != row) stackSamples!.Clear();
                row = note.StartMs;
                if (stackSamples!.Add(note.Sample)) PlayHit(note, at, i == lane ? capture : default);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void PlayHit(in Note note, double at, in SampleCapture capture)
    {
        if (stackSamples != null || note.Kind == NoteKind.Roll)
            Feedback.Repeat(note.Lane, at, Keys.Time(at));
        if (rebuilding && !note.Sample.Muted) chartSounds?.SkipHit(note.Sample);
        bool audible = !rebuilding && !note.Sample.Muted && (sounds != null || chartSounds != null);
        if (!audible && Storyboard is not { HasTriggers: true }) return;
        var point = Chart.Timing.SamplePointAt(note.StartMs);
        Storyboard?.Hit(at, note.Sample, point);
        if (!audible) return;
        int replaced = chartSounds?.Hit(note.Sample, point, capture) ?? 0;
        sounds?.Hit(note.Sample, point, replaced, capture);
        if (note.IsHold) sounds?.BeginHold(note, point);
    }

    public bool IsDown(int lane) => restoring && !HasRecordedInput ? (regrip & (1 << lane)) != 0 : Judge.IsDown(lane);
    public double DisplayTimeMs => (restoring ? Judge.TimeMs : PositionMs) - Plan.DisplayDelayMs;
    internal ITimestampedAudioClock? ScrollTimeline => restoring || Finished ? null : audio.Timeline;
    public double ScrollPosition(double ms, int group = 0) => Scroll.Position(ms, group);
}
