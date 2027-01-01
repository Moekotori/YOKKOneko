using Godot;
using YokkoNeko.Bridge;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Formatting and translation only when a new sample is published (twice a second).
public partial class TimingReadout : Label
{
    private int version;
    private Tween? notice;

    internal void Reset(ExclusiveOutputIssue fallback)
    {
        notice?.Kill();
        notice = null;
        version = 0;
        Hide();
        if (fallback == ExclusiveOutputIssue.None) return;
        Text = Fallback(fallback);
        Show();
        notice = CreateTween();
        notice.TweenInterval(1.5);
        notice.TweenCallback(Callable.From(Hide));
    }

    private string Fallback(ExclusiveOutputIssue issue) =>
        Tr("audio.shared_fallback") + "  ·  " + AudioOutputMessage.Reason(this, issue);

    internal void Present(in TimingSample sample, bool recorded, bool raw)
    {
        if (sample.Version == version) return;
        notice?.Kill();
        notice = null;
        version = sample.Version;
        string text = $"{sample.Fps:F0} FPS    ·    P95 {sample.Frame95:F2}    P99 {sample.Frame99:F2} ms";
        if (!recorded)
        {
            if (raw) text += $"\nRaw Input  {sample.RawEdges}";
            if (!raw || sample.EngineEdges != 0)
                text += (raw ? "    +    " : "\n") + $"Godot  {sample.EngineEdges}";
            if (raw && sample.RawEdges > 0)
            {
                text += "\n" + string.Format(Tr("studio.input_wait"), sample.Raw95, sample.Handled95);
                text += "\n" + string.Format(Tr("studio.snapshot"), sample.Snapshot95);
            }
            if (sample.PeriodMs > 0 && sample.Backend is AudioBackendKind.SharedWasapi or AudioBackendKind.WasapiExclusive)
            {
                var mode = sample.ExclusiveFallback ? Fallback(sample.FallbackReason)
                    : Tr(sample.Backend == AudioBackendKind.SharedWasapi ? "audio.shared" : "audio.exclusive");
                text += "\n" + mode + "    " + string.Format(Tr("audio.period"), sample.PeriodMs);
            }
            if (sample.Samples > 0)
            {
                text += "\n" + string.Format(Tr("studio.callback"), sample.Enqueue95, sample.Callback95);
                if (sample.Presentations > 0)
                    text += "\n" + string.Format(Tr("studio.presentation"), sample.Presentation95);
            }
        }
        if (sample.Underruns > 0) text += "\n" + string.Format(Tr("studio.underruns"), sample.Underruns);
        Text = text;
        Show();
    }
}
