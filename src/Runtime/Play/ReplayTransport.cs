using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Play;

// Only the owner thread updates intent. A background seek takes an immutable
// snapshot and never reads later key presses or the next slider position.
public sealed class ReplayTransport
{
    public const double MinSpeed = AudioEngineStartRequest.MinRate;
    public const double MaxSpeed = 2;
    private readonly PlaySession play;
    private readonly ReplayTimeline frames;
    private readonly double endMs;
    private double? seekMs, inFlightMs;
    public bool Busy => inFlightMs.HasValue;
    public bool Paused { get; private set; }
    public double Speed { get; private set; }
    public bool Boost { get; private set; }
    public double EffectiveSpeed => Multiplier(Speed, Boost);
    public double PositionMs => seekMs ?? inFlightMs ?? play.PausedTimeMs;

    public ReplayTransport(PlaySession play)
    {
        if (!play.HasRecordedInput) throw new ArgumentException("issue.round.replay", nameof(play));
        this.play = play;
        frames = play.PlaybackFrames;
        endMs = play.ReplayEndMs;
        Speed = play.ReplaySpeed;
        Paused = !play.ReplayPlaying;
    }

    internal static double Multiplier(double speed, bool boost) => boost ? Math.Min(MaxSpeed, speed * 2) : speed;

    public void Toggle() => Paused = !Paused;
    public void FastForward(bool held) => Boost = held;

    public void SetSpeed(double speed)
    {
        if (double.IsFinite(speed)) Speed = Math.Clamp(Math.Round(speed, 2), MinSpeed, MaxSpeed);
    }

    public void Seek(double chartMs)
    {
        if (double.IsFinite(chartMs)) seekMs = Math.Clamp(chartMs, 0, endMs);
    }

    // Arrow keys cover five seconds of viewing time. Buttons use chart seconds.
    public void Jump(bool forward) => Offset((forward ? 5 : -5) * EffectiveSpeed);
    public void Offset(double seconds) => Seek(Math.Min(PositionMs + seconds * 1000, play.TrackEndMs));

    // Keep the same transport (including a held Shift) while skipping. A long
    // authored lead-in may put the two-second approach before audio zero.
    public void SkipIntro() => seekMs = new PlayIntro(play.Chart, play.Rate).TargetMs;

    public void Step(bool forward)
    {
        Paused = true;
        seekMs = Math.Min(endMs, frames.AdjacentFrame(PositionMs, forward));
    }

    // Called at a transport boundary. Multiple commands during a rebuild collapse
    // into the newest target, including intermediate relative jumps and steps.
    public Func<CancellationToken, Task>? Begin()
    {
        if (Busy) return null;
        bool running = play.ReplayPlaying;
        bool shouldPlay = !Paused, boost = Boost;
        double speed = Speed;
        if (seekMs == play.PausedTimeMs) seekMs = null;
        if (seekMs == null && running == shouldPlay &&
            (!running || play.CanChangeReplayRate || EffectiveSpeed == play.EffectiveReplaySpeed))
        {
            play.SetReplaySpeed(speed, boost);
            return null;
        }

        var target = seekMs;
        inFlightMs = PositionMs;
        seekMs = null;
        return async token =>
        {
            if (running) await play.StopAsync().ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (target is double ms) play.PositionReplay(ms, token);
            play.SetReplaySpeed(speed, boost);
            if (shouldPlay) await play.StartAsync(true, token, resumeLeadMs: 0).ConfigureAwait(false);
        };
    }

    public void Complete() => inFlightMs = null;
}
