using YokkoNeko.Core.Mods;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// Mix levels are relative to the user's output, including the generated click.
internal sealed class MutedTrack(IAudioMixControl output, ManiaModSet mods)
{
    private double music, hits, click, musicScale, hitScale;
    private bool applied;
    private ManiaMutedMix from, target, current;
    private double elapsed, lastBeat, lastTime;
    private int combo;

    public void Seek(double time, int count, double beat)
    {
        if (!mods.Contains(ManiaModId.Muted)) return;
        combo = count;
        from = target = current = ManiaMutedPolicy.Resolve(mods, combo);
        lastBeat = beat;
        lastTime = time;
        elapsed = 0;
    }

    public void Start(bool resume, RoundPlan plan)
    {
        // A pause releases the mix for menu edits. A live retry/loop can start
        // directly, in which case the output still contains our scaled levels.
        if (!applied)
        {
            (music, hits, click) = (output.MusicVolume, output.HitSoundVolume, output.MetronomeVolume);
            applied = true;
        }
        musicScale = Math.Clamp(plan.MusicPercent, 0, 100) / 100d;
        hitScale = Math.Clamp(plan.HitPercent, 0, 100) / 100d;
        if (!mods.Contains(ManiaModId.Muted))
        {
            output.SetMixVolumes(music * musicScale, hits * hitScale, click);
            return;
        }
        if (!resume)
        {
            combo = 0;
            from = target = current = ManiaMutedPolicy.Resolve(mods, combo);
            lastBeat = double.NegativeInfinity;
            lastTime = 0;
        }
        Apply();
    }

    public void Update(double time, int count, double beat, double rate)
    {
        if (!mods.Contains(ManiaModId.Muted)) return;
        elapsed += Math.Max(0, time - lastTime) / rate;
        lastTime = time;
        if (current != target)
        {
            double amount = Math.Clamp(elapsed / 500, 0, 1);
            double Fade(double a, double b) => a + (b - a) * amount;
            current = amount >= 1 ? target : new(Fade(from.MusicVolume, target.MusicVolume),
                Fade(from.HitSoundVolume, target.HitSoundVolume), Fade(from.MetronomeVolume, target.MetronomeVolume));
            Apply();
        }
        if (combo != count)
        {
            combo = count;
            from = current;
            target = ManiaMutedPolicy.Resolve(mods, count);
            elapsed = 0;
        }
        if (beat >= 0 && beat > lastBeat)
        {
            lastBeat = beat;
            if (current.MetronomeVolume > 0 && time - beat < 80) output.TriggerMetronome();
        }
    }

    private void Apply() => output.SetMixVolumes(music * musicScale * current.MusicVolume,
        hits * hitScale * current.HitSoundVolume, music * musicScale * current.MetronomeVolume);
    public void Restore()
    {
        if (!applied) return;
        output.SetMixVolumes(music, hits, click);
        applied = false;
    }
}
