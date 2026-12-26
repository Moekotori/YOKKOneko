using System.Runtime.CompilerServices;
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
    private readonly PlayInput[] automatic;
    private readonly PlayChart whole;
    private double baseRate;
    private double TransportRate => Math.Clamp(baseRate * ReplaySpeed, AudioEngineStartRequest.MinRate, AudioEngineStartRequest.MaxRate);
    public int TrackEndMs => whole.EndMs;
    public ChartDifficulty Difficulty { get; }
    public RoundPlan Plan { get; private set; }
    private bool mixedOffsets;
    public int? SuggestedSongMs => !HasRecordedInput && !mixedOffsets &&
        Judge?.Analysis is { Hits: >= 12, MedianMs: not 0 } analysis
        ? RoundPlan.ClampSong(Plan.SongMs + analysis.MedianMs) : null;
    public bool CanRecord => !HasRecordedInput && Plan.Practice == null;
    public RoundRecording? Recording { get; private set; }
    public double PlayedMs { get; private set; }
    public double ReplaySpeed { get; private set; } = 1;
    private readonly double replayOffsetMs;
    public PlayReplay? Replay { get; }
    public bool HasRecordedInput => Replay != null || Mods.IsAutomation;
    private bool PreferManualExclusive => track.PreferExclusive && !HasRecordedInput;
    public bool MayOpenExclusive => track.PreferredBackend == AudioBackendKind.WasapiExclusive || PreferManualExclusive;
    public double PausedTimeMs => Judge != null && double.IsFinite(Judge.TimeMs) ? Judge.TimeMs : Plan.Practice?.StartMs ?? 0;
    private readonly MutedTrack? muted;
    private int nextInput;
    public PlayChart Chart { get; private set; }
    public ScrollView Scroll { get; private set; }
    public StoryboardPlayer? Storyboard { get; }
    private bool Passing => Judge.Health.Value >= .5;
    public ManiaModSet Mods { get; }
    public JudgementProfile Profile { get; }
    public Judgement Judge { get; private set; } = null!;
    public double Rate { get; private set; }
    public int PausesLeft { get; private set; }
    public double PositionMs { get; private set; }
    internal int ResumeLeadMs { get; private set; }
    private double countdownTargetMs;
    public double CountdownMs => Math.Max(0, countdownTargetMs - PositionMs) / Rate;
    public bool Finished => Judge.Failed || Judge.Result.Count == Judge.Total && PositionMs >= finishMs;
    private double finishMs;
    private bool restoring;
    private int regrip;
    private SkinSoundBank? sounds;
    private ChartSoundBank? chartSounds;
    private ChartSlices? slices;
    private readonly HashSet<HitSample>? stackSamples;
    private readonly double[] laneHits = new double[PlayChart.MaxLanes];
    private readonly Grade[] laneGrades = new Grade[PlayChart.MaxLanes];
    internal Grade LastPressGrade(int lane) => laneGrades[lane];
    public double LastPressHit(int lane) => laneHits[lane];
    internal ITimestampedPreparedAudioSamplePlayback? SampleTelemetry =>
        audio.Samples is ITimestampedPreparedAudioSamplePlayback { SupportsSampleTriggerTelemetry: true } sink ? sink : null;

    public async Task PrepareSoundsAsync(SkinSession? skins, PreparedSkin? skin, CancellationToken token,
        string[]? paths = null, bool musicRendered = false)
    {
        if (audio.Samples is not { } output) return;
        bool hasSkinSounds = skins != null && skin != null && skin.PackageId != Guid.Empty && !Mods.IsCinema;
        if (hasSkinSounds && !HasRecordedInput) InputWarmup.PrepareSkin(output);
        await audio.ClearMenuAsync(token).ConfigureAwait(false);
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
        ChartDifficulty? preparedDifficulty = null)
    {
        this.audio = audio;
        this.track = track;
        replay?.ValidateKeys(chart.Keys);
        Replay = replay;
        replayOffsetMs = replay is { UsesChartTime: false } ? chart.ReplayOffsetMs : 0;
        Mods = replay?.Mods ?? mods ?? ManiaModSet.Empty;
        Profile = replay?.Profile ?? profile ?? JudgementProfile.Default;
        if (!HasRecordedInput) InputWarmup.Prepare(Profile);
        Plan = plan ?? new();
        if (Plan.Practice != null && HasRecordedInput) throw new InvalidOperationException("回放与自动演奏不能同时练习");
        whole = ManiaBeatmapModTransformer.Apply(chart, Mods);
        Chart = Plan.Practice?.Slice(whole) ?? whole;
        // A replay supplies its own Mods. Never reuse the live selection's rating for it.
        Difficulty = replay == null && preparedDifficulty is { } prepared
            ? prepared : ChartDifficulty.Calculate(whole, Mods, algorithm: Plan.Stars);
        if (CanRecord) Recording = new(whole);
        if (!HasRecordedInput && InputWarmup.First<PlaySession>())
            InputWarmup.Compile(ApplyInput, PlayHit, PlayStackHits);
        if (Recording != null && InputWarmup.First<RoundRecording>())
            InputWarmup.Compile(Recording.Add);
        if (Chart.Storyboard is { } board) Storyboard = new(board);
        if (whole.HasStacks) stackSamples = new(whole.MaxStackSize);
        Scroll = new(Chart, Mods.Contains(ManiaModId.ConstantSpeed));
        automatic = Mods.IsAutomation ? ManiaBeatmapModTransformer.AutoInputs(Chart, Mods, Profile) : [];
        if (Mods.HasDynamicRate && audio.Rate == null) throw new NotSupportedException("当前输出不支持动态变速");
        if (Mods.Contains(ManiaModId.Muted) || Plan.MusicPercent != 100 || Plan.HitPercent != 100)
            muted = new(audio.Mix ?? throw new NotSupportedException("当前输出不支持混音"), Mods, Plan);
    }

    // Called while stopped. Reuse the already decoded media but restart with fresh rules and cursors.
    public void SetPractice(PracticeRange range)
    {
        if (HasRecordedInput) throw new InvalidOperationException("回放与自动演奏不能同时练习");
        var slice = range.Slice(whole);
        Scroll = new(slice, Mods.Contains(ManiaModId.ConstantSpeed));
        Chart = slice;
        Recording = null;
        Plan = Plan with { Practice = range };
    }

    public void SetReplaySpeed(double speed)
    {
        if (Replay == null || !double.IsFinite(speed) || speed is < .5 or > 2)
            throw new ArgumentOutOfRangeException(nameof(speed));
        ReplaySpeed = speed;
    }

    // Change the inverse audio seek on the next start. Earlier inputs are already
    // in chart time and must never be shifted or judged again.
    public void SetOffsets(int global, int song, int stable, int visual)
    {
        if (Replay != null || Plan.RecordedOffset != null || audio.HasTrack)
            throw new InvalidOperationException("Offsets require a stopped, non-replay round.");
        var updated = Plan with { GlobalMs = global, SongMs = song, StableMs = stable, VisualMs = visual };
        if (updated.OffsetMs != Plan.OffsetMs)
        {
            if (Judge?.Analysis?.Hits > 0) mixedOffsets = true;
            chartSounds?.SeekCues(Math.Max(Plan.Practice?.StartMs ?? int.MinValue, PausedTimeMs + updated.OffsetMs));
        }
        Plan = updated;
    }

    public async Task StartAsync(bool resume, CancellationToken token, double countInMs = 0, int resumeLeadMs = DefaultLeadMs)
    {
        // A cancelled first open has no accepted audio position to resume yet.
        if (resume && !double.IsFinite(Judge.TimeMs)) resume = false;
        if (!resume)
        {
            mixedOffsets = false;
            Judge = new(Chart, Mods, Profile) { Analysis = new(Chart.StartMs, Chart.EndMs) };
            Recording?.Reset();
            sounds?.StopHolds(true);
            PlayedMs = 0;
            Array.Fill(laneHits, double.NegativeInfinity);
            Array.Clear(laneGrades);
            nextInput = 0;
            chartSounds?.Restart(Plan.Practice?.StartMs ?? int.MinValue);
            Storyboard?.Reset();
            baseRate = Mods.PlaybackRateAt(Plan.Practice?.StartMs ?? whole.StartMs, whole.StartMs, whole.EndMs);
            PausesLeft = Mods.Contains(ManiaModId.NoPause) ? Mods.NoPauseAllowedPauses : int.MaxValue;
        }
        restoring = resume;
        regrip = 0;
        Rate = TransportRate;
        // Freeze the target for this start. Resuming during the opening lead-in
        // must not restart the original countdown once the regrip window closes.
        countdownTargetMs = resume ? Judge.TimeMs : Plan.Practice?.StartMs ?? 0;
        double start = resume || Plan.Practice != null ? countdownTargetMs + Plan.OffsetMs : 0;
        // Only the silence before a negative chart position scales with the transport.
        // The player's preparation interval is measured in real milliseconds.
        ResumeLeadMs = resume ? Math.Clamp(resumeLeadMs, 0, 10_000) : 0;
        bool storyCues = Chart.Samples.HasStoryboardCues && Chart.Samples.Cues.Length > 0;
        double lead = Math.Max(-start, 0) / Rate + (resume ? ResumeLeadMs : DefaultLeadMs);
        if (!resume && Plan.Practice == null)
        {
            lead = Math.Max(Math.Max(DefaultLeadMs, -(Chart.StartMs + Plan.OffsetMs) / Rate + 150), Chart.AudioLeadInMs / Rate);
            // Cues run on the music clock. Visuals also include the user's
            // chart and display offsets. Video preroll alone never delays play.
            if (Storyboard?.Board is { FitToStage: false } board)
                lead = Math.Max(lead, -(board.Start + Plan.OffsetMs + Plan.DisplayDelayMs) / Rate);
            if (storyCues)
                lead = Math.Max(lead, -Chart.Samples.Cues[0].At / Rate);
        }
        if (!resume && double.IsFinite(countInMs)) lead = Math.Max(lead, countInMs);
        var request = track with
        {
            PreferExclusive = PreferManualExclusive,
            StartMilliseconds = Math.Max(start, 0),
            LeadInMilliseconds = (int)Math.Ceiling(Math.Min(AudioEngineStartRequest.MaxLeadInMilliseconds, lead)),
            PlaybackRate = Rate,
            DynamicPlaybackRate = Mods.HasDynamicRate,
            PitchMode = Mods.ChangesAudioPitch ? AudioPitchMode.ScaleWithRate : AudioPitchMode.Preserve,
            FixedFrequencyScale = Mods.FixedAudioFrequencyScale
        };
        muted?.Start(resume);
        try { await audio.PlayAsync(request, token).ConfigureAwait(false); }
        catch { muted?.Restore(); throw; }
        finishMs = Math.Clamp(audio.DurationMilliseconds, Chart.EndMs + 850, Chart.EndMs + 3000);
        if (Storyboard != null || storyCues)
        {
            // Allow authored outros, without waiting for stray commands hours after the audio.
            double audioEnd = audio.DurationMilliseconds - Plan.OffsetMs;
            double end = Storyboard == null ? 0 : Storyboard.Board.OutroEnd + Plan.DisplayDelayMs;
            if (Mods.IsCinema) end = Math.Max(end, audioEnd);
            if (storyCues)
                end = Math.Max(end, Chart.Samples.Cues[^1].At - Plan.OffsetMs + 850);
            finishMs = Math.Max(finishMs, Math.Min(end, audioEnd + 3000));
        }
        if (Plan.Practice is { } practice) finishMs = Math.Min(practice.EndMs, whole.EndMs + 1000d);
        PositionMs = audio.Snapshot.PlaybackTimeMilliseconds - Plan.OffsetMs;
        if (!resume) Advance(-1, false);
    }

    public async ValueTask StopAsync()
    {
        sounds?.StopHolds(false);
        try { await audio.StopAsync().ConfigureAwait(false); }
        finally { muted?.Restore(); }
    }

    public bool TryPause(bool focusLost)
    {
        if (focusLost) return true;
        if (PausesLeft == 0) return false;
        if (PausesLeft != int.MaxValue) PausesLeft--;
        return true;
    }

    public void Tick(long timestamp, long frequency, int lane = -1, bool down = false)
    {
        if (lane >= 0 && Replay != null) return;
        if (!TryReadClock(out var clock)) throw new InvalidOperationException("音频设备已中断，请检查输出后重试");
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
            throw new InvalidOperationException("音频设备已中断，请检查输出后重试");
        return true;
    }

    internal void Tick(in AudioEngineSnapshot snapshot, long timestamp, long frequency, int lane = -1, bool down = false,
        in SampleCapture capture = default)
    {
        double at = audio.TimeAt(snapshot, timestamp, frequency) - Plan.OffsetMs;
        double previous = Math.Max(PositionMs, restoring ? Judge.TimeMs : Plan.Practice?.StartMs ?? 0);
        PositionMs = Math.Max(PositionMs, at);
        if (restoring)
        {
            if (PositionMs < Judge.TimeMs)
            {
                if (lane >= 0) regrip = down ? regrip | (1 << lane) : regrip & ~(1 << lane);
                return;
            }
            if (!HasRecordedInput)
            {
                Recording?.Add(new(Judge.TimeMs, 0, false) { RegripCode = regrip + 1 });
                Judge.Resume(regrip);
            }
            restoring = false;
        }
        PlayedMs += Math.Max(0, PositionMs - previous) / Rate;
        Advance(lane, down, capture);
        // Transport commands stay out of the input event path.
        if (lane >= 0) return;
        if (Plan.Practice is not { } range || PositionMs + Plan.OffsetMs < range.EndMs)
            chartSounds?.Advance(PositionMs + Plan.OffsetMs, Passing);
        muted?.Update(PositionMs, Judge.Result.Combo, Chart.Timing.LastBeat(PositionMs), Rate);
        if (Mods.HasDynamicRate)
        {
            baseRate = Judge.Adaptive is { } adaptive ? Math.Round(adaptive.CurrentRate, 3) :
                Mods.PlaybackRateAt(PositionMs, whole.StartMs, whole.EndMs);
            double rate = TransportRate;
            if (rate != Rate)
            {
                audio.Rate!.SetPlaybackRate(rate);
                Rate = rate;
            }
        }
    }

    private void Advance(int lane, bool down, in SampleCapture capture = default)
    {
        int combo = Judge.Result.Combo;
        int misses = Judge.Result.Miss;
        int mines = Judge.TriggeredMines;
        if (HasRecordedInput)
        {
            ReadOnlySpan<PlayInput> inputs = Replay != null ? Replay.Inputs : automatic;
            while (nextInput < inputs.Length && inputs[nextInput].TimeMs + replayOffsetMs <= PositionMs)
            {
                var input = inputs[nextInput++];
                ApplyInput(input with { TimeMs = input.TimeMs + replayOffsetMs });
            }
        }
        if (HasRecordedInput || lane < 0)
        {
            Judge.Advance(PositionMs);
            if (stackSamples != null) PlayStackHits(PositionMs);
        }
        else ApplyInput(new(PositionMs, lane, down), capture);
        if (Judge.TriggeredMines != mines) chartSounds?.Mine();
        if (Judge.Result.Miss > misses) Storyboard?.Miss(PositionMs);
        sounds?.SyncHolds(Judge);
        Storyboard?.SetPassing(PositionMs, Passing);
        if (combo >= 20 && Judge.Result.Combo < combo) sounds?.BreakCombo();
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void ApplyInput(PlayInput input, in SampleCapture capture = default)
    {
        if (input.RegripCode != 0)
        {
            Judge.Advance(input.TimeMs);
            if (stackSamples != null) PlayStackHits(input.TimeMs);
            Judge.Resume(input.RegripCode - 1);
            return;
        }
        Recording?.Add(input);
        int mines = Judge.TriggeredMines;
        var hit = Judge.Apply(input);
        if (HasRecordedInput) Storyboard?.SetPassing(input.TimeMs, Passing);
        if (stackSamples != null)
        {
            PlayStackHits(input.TimeMs, input.Lane, capture);
            if (!Judge.StackHits(input.Lane).IsEmpty) return;
        }
        if (hit is { } note) PlayHit(note, input.TimeMs, capture);
        else if (input.Down && mines == Judge.TriggeredMines && !Judge.Holding(input.Lane))
            chartSounds?.EmptyPress(input.Lane, input.TimeMs, capture);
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
        laneHits[note.Lane] = at;
        laneGrades[note.Lane] = Judge.LastGrade;
        bool audible = !note.Sample.Muted && (sounds != null || chartSounds != null);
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
    public double ScrollPosition(double ms, int group = 0) => Scroll.Position(ms, group);
}
