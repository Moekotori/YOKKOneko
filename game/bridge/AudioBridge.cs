using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Bridge;

public abstract partial class AudioBridge : Node
{
    private readonly CancellationTokenSource lifetime = new();
    private IAudioEngine engine = null!;
    private AudioSession session = null!;
    internal AudioSession Session => session;
    [Signal] public delegate void CalibrationEndedEventHandler();
    public bool Measuring { get; private set; }
    internal double Gain => ((IAudioMixControl)engine).MusicVolume;
    internal void BeginCalibration() => Measuring = true;
    internal void EndCalibration()
    {
        Measuring = false;
        EmitSignal(SignalName.CalibrationEnded);
    }
    internal Library.MixTrack MixTrack { get; set; } = null!;
    private Task operation = Task.CompletedTask;
    private Task idle = Task.CompletedTask;
    private CancellationTokenSource? idleStop;

    protected void Bind(IAudioEngine output)
    {
        engine = output;
        session = new AudioSession(output);
    }

    public bool Busy() => !operation.IsCompleted;

    public void SetMenuSkin(SkinBridge skin) => session.Menu = skin.MenuSounds;
    public bool MenuActive() => !idle.IsCompleted;
    public void Click(int kind) => session.Click(kind);

    public void HomeClick(int kind, int mode, string id, int hz, int frames)
    {
        if (Measuring || Busy() || session.Menu == null || ((IAudioMixControl)engine).HitSoundVolume <= 0) return;
        if (MenuActive() || session.IsPaused || session.Snapshot.Status.IsRunning)
        {
            session.Click(kind);
            return;
        }
        // Only a user gesture may open the endpoint on a silent home screen.
        idleStop?.Dispose();
        idleStop = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var token = idleStop.Token;
        idle = Task.Run(async () =>
        {
            try
            {
                await session.PlayMenuAsync(new("", (AudioBackendKind)mode, id, hz, frames), token);
                if (!token.IsCancellationRequested && session.Click(kind))
                    await Task.Delay(950, token);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { GD.PushWarning(ex.Message); }
            finally { await session.StopAsync(); }
        });
    }

    public string ErrorMessage() => AudioOutputMessage.Error(this, operation.Exception?.GetBaseException());

    private void Submit(Func<CancellationToken, ValueTask> action)
    {
        if (Busy()) throw new InvalidOperationException("Audio command already in progress.");
        var token = lifetime.Token;
        idleStop?.Cancel();
        var pending = idle;
        operation = Task.Run(async () =>
        {
            await pending.ConfigureAwait(false);
            await action(token).ConfigureAwait(false);
        }, token);
    }

    public void PlayTrack(string path, int mode, string id, int hz, int frames, double seconds, double volume)
    {
        Submit(token =>
        {
            SetGain(volume);
            return session.PlayMenuAsync(new(path, (AudioBackendKind)mode, id, hz, frames, seconds * 1000), token);
        });
    }

    public void SwitchOutput(int mode, string id, int hz, int frames) =>
        Submit(token => session.SwitchOutputAsync((AudioBackendKind)mode, id, hz, frames, token));

    public void StopOutput() => Submit(_ => session.StopAsync());

    public void SetPaused(bool paused) =>
        Submit(token => paused ? session.PauseAsync() : session.ResumeAsync(token));

    public void SetGain(double volume) =>
        ((IAudioMixControl)engine).SetMixVolumes(Math.Clamp(volume, 0, 1), Math.Clamp(volume, 0, 1), 0);

    public double PositionSeconds() => session.Snapshot.PlaybackTimeMilliseconds / 1000;
    public double DurationSeconds() => session.DurationMilliseconds / 1000;
    public bool Running() => session.Snapshot.Status.IsRunning;
    public bool Paused() => session.IsPaused;

    public string OutputStatus()
    {
        var s = session.Snapshot.Status;
        if (s.IsFaulted) return string.Format(Tr("audio.stopped"), s.BackendError, s.BackendErrorStage);
        if (!s.IsRunning) return "";
        var queue = s.AutomaticAsioBuffer ? string.Format(Tr("audio.auto_buffer"), s.BufferSize)
            : s.SharedTargetFrames == 0 ? string.Format(Tr("audio.buffer"), s.BufferSize)
            : string.Format(Tr("audio.queue"), s.SharedTargetFrames, s.BufferSize);
        var period = s.DevicePeriodFrames * 1000.0 / s.SampleRate;
        string detail;
        if (s.CallbackDeadlineMissCount + s.BackendOverloadCount + s.UnderrunCount > 0)
            detail = Tr("audio.underrun");
        else if (s.SharedMarginRestored)
            detail = Tr("audio.margin");
        else if (s.HasRepeatedCadenceMisses)
            detail = Tr("audio.jitter");
        else
            detail = string.Format(Tr("audio.latency"), s.EstimatedOutputLatencyMilliseconds);
        return string.Format(Tr("audio.status"), s.ActiveBackend, s.SampleRate, queue, period, detail);
    }

    [Signal]
    public delegate void DevicesReadyEventHandler(Godot.Collections.Array<Godot.Collections.Dictionary> devices, string error);

    private int refreshId;
    public async void RefreshDevices()
    {
        var id = ++refreshId;
        var list = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        string error = "";
        try
        {
            foreach (var device in await engine.GetOutputDevicesAsync(lifetime.Token))
                list.Add(new() { ["id"] = device.Id, ["name"] = device.Name,
                    ["mode"] = (int)device.Backend, ["is_default"] = device.IsDefault });
        }
        catch (Exception ex) { error = ex.Message; }
        if (id == refreshId && !lifetime.IsCancellationRequested)
            EmitSignal(SignalName.DevicesReady, list, error);
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        // Worker operations never await the scene thread. Release the driver before unloading the assembly.
        try { Task.WhenAll(operation, idle).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { GD.PushWarning(ex.Message); }
        try { session?.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
        catch (Exception ex) { GD.PushWarning(ex.Message); }
        idleStop?.Dispose();
        lifetime.Dispose();
    }
}
