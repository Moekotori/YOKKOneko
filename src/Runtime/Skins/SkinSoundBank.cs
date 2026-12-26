using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Skins;

public interface ISkinSounds : IDisposable
{
    IReadOnlyDictionary<int, string> Paths { get; }
}

// Bind paths once before playback. On a hit only fixed slots and predecoded handles are touched.
public sealed class SkinSoundBank(IPreparedAudioSamplePlayback output, bool layered)
{
    private const int Slides = 13;
    public const int MenuStart = 19;
    public static IReadOnlyList<string> Names { get; } = Array.AsReadOnly(new[]
    {
        "normal-hitnormal", "normal-hitwhistle", "normal-hitfinish", "normal-hitclap",
        "soft-hitnormal", "soft-hitwhistle", "soft-hitfinish", "soft-hitclap",
        "drum-hitnormal", "drum-hitwhistle", "drum-hitfinish", "drum-hitclap", "combobreak",
        "normal-sliderslide", "normal-sliderwhistle", "soft-sliderslide", "soft-sliderwhistle",
        "drum-sliderslide", "drum-sliderwhistle", "menuclick", "menuback", "menuhit", "select-difficulty"
    });
    private readonly PreparedAudioSampleHandle?[] handles = new PreparedAudioSampleHandle?[MenuStart];
    private readonly Hold[] holds = new Hold[PlayChart.MaxLanes];
    private int activeMask;
    private struct Hold
    {
        public PreparedAudioSampleHandle? Slide, Whistle;
        public double Gain;
        public int EndMs;
        public uint SlideId, WhistleId;
    }

    public async Task BindAsync(ISkinSounds files, CancellationToken token, string[]? chartPaths = null)
    {
        var paths = files.Paths.Where(p => p.Key is >= 0 and < MenuStart).Select(p => p.Value)
            .Concat(chartPaths ?? []).Where(p => p.Length > 0).ToArray();
        await output.PrepareSamplesAsync(paths, token).ConfigureAwait(false);
        foreach (var (slot, path) in files.Paths)
            if (slot is >= 0 and < MenuStart && output.TryGetPreparedSampleHandle(path, out var handle)) handles[slot] = handle;
    }

    public void Hit(HitSample sample, TimingChange point, int replaced = 0) =>
        Hit(sample, point, replaced, default);

    internal void Hit(HitSample sample, TimingChange point, int replaced, in SampleCapture capture)
    {
        int normal = sample.Normal is >= 1 and <= 3 ? sample.Normal : point.SampleSet;
        int addition = sample.Addition is >= 1 and <= 3 ? sample.Addition : normal;
        double gain = (sample.Volume is > 0 and <= 100 ? sample.Volume : point.Volume) / 100d;
        if ((replaced & 1) == 0 && (layered || (sample.Flags & 14) == 0 || (sample.Flags & 1) != 0))
            Trigger(normal, 0, gain, capture);
        int flags = sample.Flags & ~replaced;
        if ((flags & 2) != 0) Trigger(addition, 1, gain, capture);
        if ((flags & 4) != 0) Trigger(addition, 2, gain, capture);
        if ((flags & 8) != 0) Trigger(addition, 3, gain, capture);
    }

    private void Trigger(int bank, int type, double gain, in SampleCapture capture)
    {
        int slot = (Math.Clamp(bank, 1, 3) - 1) * 4 + type;
        if ((handles[slot] ?? handles[type]) is { } handle)
            capture.Trigger(output, handle, gain);
    }

    public void BreakCombo()
    {
        if (handles[12] is { } handle) output.TriggerPreparedSample(handle, 1);
    }

    public void BeginHold(in Note note, TimingChange point)
    {
        if (note.Kind != NoteKind.Normal || !note.IsHold || note.Sample.Muted) return;
        ref var hold = ref holds[note.Lane];
        if ((activeMask & (1 << note.Lane)) != 0 && hold.EndMs >= note.EndMs) return;
        Stop(ref hold);
        var sample = note.Sample;
        int bank = sample.Normal is >= 1 and <= 3 ? sample.Normal : Math.Clamp((int)point.SampleSet, 1, 3);
        int addition = sample.Addition is >= 1 and <= 3 ? sample.Addition : bank;
        hold.Slide = handles[Slides + (bank - 1) * 2] ?? handles[Slides];
        hold.Whistle = (sample.Flags & 2) == 0 ? null :
            handles[Slides + (addition - 1) * 2 + 1] ?? handles[Slides + 1];
        hold.Gain = (sample.Volume is > 0 and <= 100 ? sample.Volume : point.Volume) / 100d;
        hold.EndMs = note.EndMs;
        if (hold.Slide.HasValue || hold.Whistle.HasValue) activeMask |= 1 << note.Lane;
    }

    // Reconcile with actual judgement, including release grace, pause re-grips and replay.
    public void SyncHolds(Judgement judge)
    {
        for (int mask = activeMask; mask != 0; mask &= mask - 1)
        {
            int lane = System.Numerics.BitOperations.TrailingZeroCount((uint)mask);
            ref var hold = ref holds[lane];
            bool ended = judge.Failed || judge.TimeMs >= hold.EndMs || !judge.Holding(lane);
            if (ended || !judge.IsDown(lane))
            {
                Stop(ref hold);
                if (ended) activeMask &= ~(1 << lane);
                continue;
            }
            if (hold.SlideId == 0 && hold.Slide is { } slide)
                hold.SlideId = output.StartLoopingPreparedSample(slide, hold.Gain);
            if (hold.WhistleId == 0 && hold.Whistle is { } whistle)
                hold.WhistleId = output.StartLoopingPreparedSample(whistle, hold.Gain);
        }
    }

    private void Stop(ref Hold hold)
    {
        if (hold.SlideId != 0) output.StopLoopingSample(hold.SlideId);
        if (hold.WhistleId != 0) output.StopLoopingSample(hold.WhistleId);
        hold.SlideId = hold.WhistleId = 0;
    }

    public void StopHolds(bool reset)
    {
        foreach (ref var hold in holds.AsSpan()) Stop(ref hold);
        if (reset) activeMask = 0;
    }

    public ValueTask ReleaseAsync()
    {
        StopHolds(true);
        return output.PrepareSamplesAsync(Array.Empty<string>());
    }
}
