using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Core.Skins;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

// Calling thread owns judgement. While a transport command is pending the view does not tick.
public sealed class PlaySession
{
    private readonly AudioSession audio;
    private readonly AudioEngineStartRequest track;
    private readonly PlayInput[] automatic;
    private readonly PlayChart whole;
    private double baseRate;
    public int TrackEndMs => whole.EndMs;
    public ChartDifficulty Difficulty { get; }
    public RoundPlan Plan { get; private set; }
    public bool CanRecord => !HasRecordedInput && Plan.Practice == null;
    public RoundRecording? Recording { get; private set; }
    public double PlayedMs { get; private set; }
    public double ReplaySpeed { get; private set; } = 1;
    private readonly double replayOffsetMs;
    public PlayReplay? Replay { get; }
    public bool HasRecordedInput => Replay != null || Mods.IsAutomation;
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
    public double CountdownMs => Math.Max(0, (restoring ? Judge.TimeMs : Plan.Practice?.StartMs ?? 0) - PositionMs) / Rate;
    public bool Finished => Judge.Failed || Judge.Result.Count == Judge.Total && PositionMs >= finishMs;
    private double finishMs;
    private bool restoring;
    private int regrip;
    private SkinSoundBank? sounds;
    private ChartSoundBank? chartSounds;
    private readonly HashSet<HitSample>? stackSamples;
    private readonly double[] laneHits = new double[7];
    public double LastPressHit(int lane) => laneHits[lane];

    public async Task PrepareSoundsAsync(SkinSession? skins, SkinMode? mode, CancellationToken token,
        string[]? paths = null, bool musicRendered = false)
    {
        if (audio.Samples is not { } output) return;
        await audio.ClearMenuAsync(token).ConfigureAwait(false);
        if (skins != null && mode != null && !Mods.IsCinema)
            sounds = await skins.BindSoundsAsync(mode, output, token, paths).ConfigureAwait(false);
        if (paths == null || !paths.Any(p => p.Length > 0)) return;
        if (sounds == null)
            await output.PrepareSamplesAsync(paths.Where(p => p.Length > 0).ToArray(), token).ConfigureAwait(false);
        chartSounds = new(output, musicRendered ? whole.Samples with { Cues = [] } : whole.Samples, paths);
    }

    public async ValueTask ReleaseSoundsAsync()
    {
        if (sounds != null) await sounds.ReleaseAsync().ConfigureAwait(false);
        else if (chartSounds != null) await audio.Samples!.PrepareSamplesAsync([]).ConfigureAwait(false);
        sounds = null;
        chartSounds = null;
    }

    public PlaySession(PlayChart chart, AudioSession audio, AudioEngineStartRequest track, ManiaModSet? mods = null,
        JudgementProfile? profile = null, PlayReplay? replay = null, RoundPlan? plan = null)
    {
        this.audio = audio;
        this.track = track;
        replay?.ValidateKeys(chart.Keys);
        Replay = replay;
        replayOffsetMs = replay is { UsesChartTime: false } ? chart.ReplayOffsetMs : 0;
        Mods = replay?.Mods ?? mods ?? ManiaModSet.Empty;
        Profile = replay?.Profile ?? profile ?? JudgementProfile.Default;
        Plan = plan ?? new();
        if (Plan.Practice != null && HasRecordedInput) throw new InvalidOperationException("回放与自动演奏不能同时练习");
        whole = ManiaBeatmapModTransformer.Apply(chart, Mods);
        Chart = Plan.Practice?.Slice(whole) ?? whole;
        Difficulty = ChartDifficulty.Calculate(whole, Mods);
        if (CanRecord) Recording = new(whole);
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

    public async Task StartAsync(bool resume, CancellationToken token, double countInMs = 0)
    {
        if (!resume)
        {
            Judge = new(Chart, Mods, Profile) { Analysis = new(Chart.StartMs, Chart.EndMs) };
            Recording?.Reset();
            sounds?.StopHolds(true);
            PlayedMs = 0;
            Array.Fill(laneHits, double.NegativeInfinity);
            nextInput = 0;
            chartSounds?.Restart(Plan.Practice?.StartMs ?? int.MinValue);
            Storyboard?.Reset();
            baseRate = Mods.PlaybackRateAt(Plan.Practice?.StartMs ?? whole.StartMs, whole.StartMs, whole.EndMs);
            PausesLeft = Mods.Contains(ManiaModId.NoPause) ? Mods.NoPauseAllowedPauses : int.MaxValue;
        }
        restoring = resume;
        regrip = 0;
        Rate = Math.Clamp(baseRate * ReplaySpeed, .25, 4);
        double start = resume ? Judge.TimeMs + Plan.OffsetMs :
            Plan.Practice is { } range ? range.StartMs + Plan.OffsetMs : 0;
        double lead = Math.Max(-start, 0) / Rate + 1500;
        if (!resume && Plan.Practice == null)
            lead = Math.Max(Math.Max(1500, -(Chart.StartMs + Plan.OffsetMs) / Rate + 150), Chart.AudioLeadInMs / Rate);
        if (!resume && double.IsFinite(countInMs)) lead = Math.Max(lead, countInMs);
        var request = track with
        {
            StartMilliseconds = Math.Max(start, 0),
            LeadInMilliseconds = (int)Math.Ceiling(Math.Min(10_000, lead)),
            PlaybackRate = Rate,
            DynamicPlaybackRate = Mods.HasDynamicRate,
            PitchMode = Mods.ChangesAudioPitch ? AudioPitchMode.ScaleWithRate : AudioPitchMode.Preserve,
            FixedFrequencyScale = Mods.FixedAudioFrequencyScale
        };
        muted?.Start(resume);
        try { await audio.PlayAsync(request, token).ConfigureAwait(false); }
        catch { muted?.Restore(); throw; }
        finishMs = Math.Clamp(audio.DurationMilliseconds, Chart.EndMs + 850, Chart.EndMs + 3000);
        if (Storyboard != null)
        {
            // Allow authored outros, without waiting for stray commands hours after the audio.
            double end = Mods.IsCinema ? audio.DurationMilliseconds : Storyboard.Board.End;
            finishMs = Math.Max(finishMs, Math.Min(end, audio.DurationMilliseconds + 3000));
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
        var snapshot = audio.Snapshot;
        if (!snapshot.Status.IsRunning || snapshot.Status.IsFaulted)
            throw new InvalidOperationException("音频设备已中断，请检查输出后重试");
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
                Recording?.Add(new(Judge.TimeMs, 0, false) { RegripCode = (byte)(regrip + 1) });
                Judge.Resume(regrip);
            }
            restoring = false;
        }
        PlayedMs += Math.Max(0, PositionMs - previous) / Rate;
        Advance(lane, down);
        // Transport commands stay out of the input event path.
        if (lane >= 0) return;
        if (Plan.Practice is not { } range || PositionMs + Plan.OffsetMs < range.EndMs)
            chartSounds?.Advance(PositionMs + Plan.OffsetMs, Passing);
        muted?.Update(PositionMs, Judge.Result.Combo, Chart.Timing.LastBeat(PositionMs), Rate);
        if (Mods.HasDynamicRate)
        {
            baseRate = Judge.Adaptive is { } adaptive ? Math.Round(adaptive.CurrentRate, 3) :
                Mods.PlaybackRateAt(PositionMs, whole.StartMs, whole.EndMs);
            double rate = Math.Clamp(baseRate * ReplaySpeed, .25, 4);
            if (rate != Rate)
            {
                audio.Rate!.SetPlaybackRate(rate);
                Rate = rate;
            }
        }
    }

    private void Advance(int lane, bool down)
    {
        int combo = Judge.Result.Combo;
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
        else ApplyInput(new(PositionMs, lane, down));
        sounds?.SyncHolds(Judge);
        Storyboard?.SetPassing(PositionMs, Passing);
        if (combo >= 20 && Judge.Result.Combo < combo) sounds?.BreakCombo();
    }

    private void ApplyInput(PlayInput input)
    {
        if (input.RegripCode != 0)
        {
            Judge.Advance(input.TimeMs);
            if (stackSamples != null) PlayStackHits(input.TimeMs);
            Judge.Resume(input.RegripCode - 1);
            return;
        }
        Recording?.Add(input);
        var hit = Judge.Apply(input);
        if (stackSamples != null)
        {
            PlayStackHits(input.TimeMs);
            if (!Judge.StackHits(input.Lane).IsEmpty) return;
        }
        if (hit is { } note) PlayHit(note, input.TimeMs);
    }

    private void PlayStackHits(double at)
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
                if (stackSamples!.Add(note.Sample)) PlayHit(note, at);
            }
        }
    }

    private void PlayHit(in Note note, double at)
    {
        laneHits[note.Lane] = at;
        bool audible = !note.Sample.Muted && (sounds != null || chartSounds != null);
        if (!audible && Storyboard is not { HasTriggers: true }) return;
        var point = Chart.Timing.SamplePointAt(note.StartMs);
        Storyboard?.Hit(at, note.Sample, point);
        if (!audible) return;
        int replaced = chartSounds?.Hit(note.Sample, point) ?? 0;
        sounds?.Hit(note.Sample, point, replaced);
        if (note.IsHold) sounds?.BeginHold(note, point);
    }

    public bool IsDown(int lane) => restoring && !HasRecordedInput ? (regrip & (1 << lane)) != 0 : Judge.IsDown(lane);
    public double DisplayTimeMs => (restoring ? Judge.TimeMs : PositionMs) - Plan.DisplayDelayMs;
    public double ScrollPosition(double ms, int group = 0) => Scroll.Position(ms, group);
}
