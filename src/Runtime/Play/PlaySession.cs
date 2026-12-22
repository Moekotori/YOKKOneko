using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Runtime.Play;

// Calling thread owns judgement. While a transport command is pending the view does not tick.
public sealed class PlaySession
{
    private readonly AudioSession audio;
    private readonly AudioEngineStartRequest track;
    private readonly PlayInput[] automatic;
    private readonly MutedTrack? muted;
    private int nextInput;
    public PlayChart Chart { get; }
    public ScrollView Scroll { get; }
    public ManiaModSet Mods { get; }
    public Judgement Judge { get; private set; } = null!;
    public double Rate { get; private set; }
    public int PausesLeft { get; private set; }
    public double PositionMs { get; private set; }
    public double CountdownMs => Math.Max(0, (restoring ? Judge.TimeMs : 0) - PositionMs) / Rate;
    public bool Finished => Judge.Failed || Judge.Result.Count == Chart.Count && PositionMs >= finishMs;
    private double finishMs;
    private bool restoring;
    private int regrip;
    private SkinSoundBank? sounds;
    private ChartSoundBank? chartSounds;
    private readonly double[] laneHits = new double[7];
    public double LastPressHit(int lane) => laneHits[lane];

    public async Task PrepareSoundsAsync(SkinSession? skins, SkinMode? mode, CancellationToken token,
        string[]? paths = null)
    {
        if (audio.Samples is not { } output) return;
        if (skins != null && mode != null && !Mods.IsCinema)
            sounds = await skins.BindSoundsAsync(mode, output, token, paths).ConfigureAwait(false);
        if (paths == null || !paths.Any(p => p.Length > 0)) return;
        if (sounds == null)
            await output.PrepareSamplesAsync(paths.Where(p => p.Length > 0).ToArray(), token).ConfigureAwait(false);
        chartSounds = new(output, Chart.Samples, paths);
    }

    public async ValueTask ReleaseSoundsAsync()
    {
        if (sounds != null) await sounds.ReleaseAsync().ConfigureAwait(false);
        else if (chartSounds != null) await audio.Samples!.PrepareSamplesAsync([]).ConfigureAwait(false);
        sounds = null;
        chartSounds = null;
    }

    public PlaySession(PlayChart chart, AudioSession audio, AudioEngineStartRequest track, ManiaModSet? mods = null)
    {
        this.audio = audio;
        this.track = track;
        Mods = mods ?? ManiaModSet.Empty;
        Chart = ManiaBeatmapModTransformer.Apply(chart, Mods);
        Scroll = new(Chart, Mods.Contains(ManiaModId.ConstantSpeed));
        automatic = Mods.IsAutomation ? ManiaBeatmapModTransformer.AutoInputs(Chart) : [];
        if (Mods.HasDynamicRate && audio.Rate == null) throw new NotSupportedException("当前输出不支持动态变速");
        if (Mods.Contains(ManiaModId.Muted))
            muted = new(audio.Mix ?? throw new NotSupportedException("当前输出不支持混音"), Mods);
    }

    public async Task StartAsync(bool resume, CancellationToken token)
    {
        if (!resume)
        {
            Judge = new(Chart, Mods);
            Array.Fill(laneHits, double.NegativeInfinity);
            nextInput = 0;
            chartSounds?.Restart();
            Rate = Mods.PlaybackRate;
            PausesLeft = Mods.Contains(ManiaModId.NoPause) ? Mods.NoPauseAllowedPauses : int.MaxValue;
        }
        restoring = resume;
        regrip = 0;
        double start = resume ? Judge.TimeMs : 0;
        double lead = resume ? Math.Max(-start, 0) / Rate + 1500 : Math.Max(1500, -Chart.StartMs / Rate + 150);
        var request = track with
        {
            StartMilliseconds = Math.Max(start, 0),
            LeadInMilliseconds = (int)Math.Ceiling(lead),
            PlaybackRate = Rate,
            DynamicPlaybackRate = Mods.HasDynamicRate,
            PitchMode = Mods.ChangesAudioPitch ? AudioPitchMode.ScaleWithRate : AudioPitchMode.Preserve,
            FixedFrequencyScale = Mods.FixedAudioFrequencyScale
        };
        muted?.Start(resume);
        try { await audio.PlayAsync(request, token).ConfigureAwait(false); }
        catch { muted?.Restore(); throw; }
        finishMs = Math.Clamp(audio.DurationMilliseconds, Chart.EndMs + 850, Chart.EndMs + 3000);
        PositionMs = audio.Snapshot.PlaybackTimeMilliseconds;
        if (!resume) Advance(-1, false);
    }

    public async ValueTask StopAsync()
    {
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
        var snapshot = audio.Snapshot;
        if (!snapshot.Status.IsRunning || snapshot.Status.IsFaulted)
            throw new InvalidOperationException("音频设备已中断，请检查输出后重试");
        double at = audio.TimeAt(snapshot, timestamp, frequency);
        PositionMs = Math.Max(PositionMs, at);
        if (restoring)
        {
            if (PositionMs < Judge.TimeMs)
            {
                if (lane >= 0) regrip = down ? regrip | (1 << lane) : regrip & ~(1 << lane);
                return;
            }
            if (!Mods.IsAutomation) Judge.Resume(regrip);
            restoring = false;
        }
        Advance(lane, down);
        // Transport commands stay out of the input event path.
        if (lane >= 0) return;
        chartSounds?.Advance(PositionMs);
        muted?.Update(PositionMs, Judge.Result.Combo, Chart.Timing.LastBeat(PositionMs), Rate);
        if (Mods.HasDynamicRate)
        {
            double rate = Judge.Adaptive is { } adaptive ? Math.Round(adaptive.CurrentRate, 3) :
                Mods.PlaybackRateAt(PositionMs, Chart.StartMs, Chart.EndMs);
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
        if (Mods.IsAutomation)
        {
            while (nextInput < automatic.Length && automatic[nextInput].TimeMs <= PositionMs)
                ApplyInput(automatic[nextInput++]);
            Judge.Advance(PositionMs);
        }
        else if (lane < 0) Judge.Advance(PositionMs);
        else ApplyInput(new(PositionMs, lane, down));
        if (combo >= 20 && Judge.Result.Combo < combo) sounds?.BreakCombo();
    }

    private void ApplyInput(PlayInput input)
    {
        if (Judge.Apply(input) is not { } note) return;
        laneHits[input.Lane] = input.TimeMs;
        if (note.Sample.Muted || sounds == null && chartSounds == null) return;
        var point = Chart.Timing.SamplePointAt(note.StartMs);
        int replaced = chartSounds?.Hit(note.Sample, point) ?? 0;
        sounds?.Hit(note.Sample, point, replaced);
    }

    public bool IsDown(int lane) => restoring && !Mods.IsAutomation ? (regrip & (1 << lane)) != 0 : Judge.IsDown(lane);
    public double DisplayTimeMs => restoring ? Judge.TimeMs : PositionMs;
    public double ScrollPosition(double ms, int group = 0) => Scroll.Position(ms, group);
}
