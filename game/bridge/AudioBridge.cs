using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Bridge;

public abstract partial class AudioBridge : Node
{
    private readonly CancellationTokenSource lifetime = new();
    private IAudioEngine engine = null!;
    private AudioSession session = null!;
    internal AudioSession Session => session;
    internal PreviewSession Menu { get; private set; } = null!;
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

    protected void Bind(IAudioEngine output)
    {
        engine = output;
        session = new AudioSession(output);
        Menu = new(session);
    }

    public bool Busy() => !operation.IsCompleted;

    // Only the serialized preview queue can move to song selection while opening.
    // Direct device changes, calibration and seeks must finish under their owner.
    public bool CanHandOffPreview() => !Measuring && operation == Menu.Pending;

    public string ErrorMessage() => AudioOutputMessage.Error(operation.Exception);

    private void Submit(Func<CancellationToken, ValueTask> action)
    {
        if (Busy()) throw new InvalidOperationException("issue.audio.busy");
        var token = lifetime.Token;
        operation = Task.Run(async () => await action(token).ConfigureAwait(false), token);
    }

    // The same preview and its file lease outlive the selection scene.
    internal void FollowPreview() => operation = Menu.Pending;

    public void PlayTrack(string path, int mode, string id, int hz, int frames, double seconds, double volume,
        HomeMusic music)
    {
        var chart = music.Current;
        var render = MixTrack;
        SetGain(volume);
        Menu.Start(token =>
        {
            var (file, lease, virtualMs) = chart == null ? (path, new TrackFiles(), 0) : TrackFiles.OpenPreview(chart, render, token);
            return (new(file, (AudioBackendKind)mode, id, hz, frames, seconds * 1000) { VirtualDurationMs = virtualMs }, lease);
        });
        FollowPreview();
    }

    public void SeekTrack(double seconds) => Submit(token => session.SeekAsync(seconds * 1000, token));

    public void SwitchOutput(int mode, string id, int hz, int frames) =>
        Submit(token => session.SwitchOutputAsync((AudioBackendKind)mode, id, hz, frames, token));

    public void StopOutput() => operation = Menu.StopAsync();

    public void SetPaused(bool paused) =>
        Submit(token => paused ? session.PauseAsync() : session.ResumeAsync(token));

    public void SetGain(double volume) =>
        ((IAudioMixControl)engine).SetMixVolumes(Math.Clamp(volume, 0, 1), Math.Clamp(volume, 0, 1), 0);

    public void SetEqualizer(int bassDb, int midDb, int trebleDb) =>
        ((IAudioEqualizer)engine).SetEqualizer(bassDb, midDb, trebleDb);

    public double PositionSeconds() => session.Snapshot.PlaybackTimeMilliseconds / 1000;
    private readonly byte[] spectrum = new byte[IPreviewSpectrum.Bands];
    public byte[] ReadSpectrum() =>
        !Busy() && engine is IPreviewSpectrum source && source.ReadSpectrum(spectrum) ? spectrum : [];
    public double DurationSeconds() => session.DurationMilliseconds / 1000;
    public bool Running() => session.Snapshot.Status.IsRunning;
    public bool Paused() => session.IsPaused;

    public string OutputStatus()
    {
        var s = session.Snapshot.Status;
        if (s.IsFaulted) return Core.Issue.With("audio.stopped", $"{s.BackendError:X8}", $"{s.BackendErrorStage}");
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
        var backend = s.ActiveBackend switch
        {
            AudioBackendKind.SharedWasapi => Tr("audio.shared"),
            AudioBackendKind.WasapiExclusive => Tr("audio.exclusive"),
            AudioBackendKind.Asio => "ASIO",
            AudioBackendKind.Mobile => OS.HasFeature("android") ? "AAudio" : "RemoteIO",
            _ => s.ActiveBackend.ToString()
        };
        return string.Format(Tr("audio.status"), backend, s.SampleRate, queue, period, detail);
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
        catch (Exception ex) { error = Runtime.FailureReason.Describe(ex); }
        if (id == refreshId && !lifetime.IsCancellationRequested)
            EmitSignal(SignalName.DevicesReady, list, error);
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        // Worker operations never await the scene thread. Release the driver before unloading the assembly.
        try
        {
            if (operation != Menu?.Pending) operation.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { IssueLog.Warn(ex); }
        try { Menu?.StopAsync().GetAwaiter().GetResult(); }
        catch (Exception ex) { IssueLog.Warn(ex); }
        try { session?.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
        catch (Exception ex) { IssueLog.Warn(ex); }
        lifetime.Dispose();
    }
}
