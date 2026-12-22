#if GODOT_WINDOWS
using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Core.Mods;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class SongPreview : Node
{
    [Signal] public delegate void StoppedEventHandler(string error);
    [Signal] public delegate void PatternReadyEventHandler(int index, Godot.Collections.Array<int[]> lanes, byte[] density);
    private CancellationTokenSource? pattern;
    private PreviewSession player = null!;
    private SongCatalog catalog = null!;
    private ModBridge mods = null!;
    private AudioEngineStartRequest output = null!;
    private (LibraryFile? Audio, double Rate, AudioPitchMode Pitch, double? Frequency) current;
    private Task? stopping;
    private int queued = -1;
    private bool exiting;
    private bool ownsOutput;

    public void Bind(AudioBridge audio, SongCatalog songs, ModBridge modSelector, int mode, string device, int hz, int frames)
    {
        player = new(audio.Session);
        catalog = songs;
        mods = modSelector;
        output = new("", (AudioBackendKind)mode, device, hz, frames);
    }

    public void Listen(int index)
    {
        pattern?.Cancel();
        if (stopping != null)
        {
            queued = index;
            return;
        }
        var chart = catalog.Selected(index);
        var active = mods.Active;
        var pitch = active.ChangesAudioPitch ? AudioPitchMode.ScaleWithRate : AudioPitchMode.Preserve;
        var next = (chart.Audio, active.PlaybackRate, pitch, active.FixedAudioFrequencyScale);
        if (current == next && player.Error == null) return;
        current = next;
        ownsOutput = true;
        player.Start(token =>
        {
            var files = new TrackFiles();
            try
            {
                var request = output with
                {
                    AudioPath = files.Open(chart, token),
                    StartMilliseconds = Math.Max(0, chart.Metadata.PreviewTimeMs ?? 0),
                    PlaybackRate = active.PlaybackRate, PitchMode = pitch, FixedFrequencyScale = active.FixedAudioFrequencyScale
                };
                return (request, files);
            }
            catch { files.Dispose(); throw; }
        });
    }

    public async void RequestPattern(int index, double duration)
    {
        pattern?.Cancel();
        using var request = new CancellationTokenSource();
        pattern = request;
        var chart = catalog.Selected(index);
        var active = mods.Active;
        try
        {
            var data = await Task.Run(() =>
            {
                var raw = PlayFiles.ReadNotes(chart, request.Token);
                request.Token.ThrowIfCancellationRequested();
                return ChartPreview.Build(ManiaBeatmapModTransformer.Apply(raw, active), duration * 1000, request.Token);
            }, request.Token);
            if (request.IsCancellationRequested) return;
            var lanes = new Godot.Collections.Array<int[]>();
            foreach (var lane in data.Lanes) lanes.Add(lane);
            EmitSignal(SignalName.PatternReady, index, lanes, data.Density);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!request.IsCancellationRequested) GD.PushWarning(ex.Message); }
        finally { if (pattern == request) pattern = null; }
    }

    public void Toggle() => player.Toggle();
    public void Seek(double fraction) => player.Seek(fraction);
    public bool Busy() => stopping != null || player.Busy;
    public bool Paused() => player.Paused;
    public double Duration() => ownsOutput ? player.Duration / 1000 : 0;
    public double Position() => ownsOutput ? player.Position / 1000 : 0;
    public string ErrorMessage() => player.Error ?? "";

    public bool StopPreview()
    {
        queued = -1;
        pattern?.Cancel();
        if (!ownsOutput) return false;
        if (stopping == null) Stop();
        return true;
    }

    private async void Stop()
    {
        current = default;
        string error = "";
        stopping = player.StopAsync();
        // Always report completion after the caller has subscribed to Stopped.
        await Task.Yield();
        try { await stopping; }
        catch (Exception ex) { error = ex.Message; }
        if (exiting) return;
        ownsOutput = error.Length > 0;
        stopping = null;
        if (queued >= 0 && error.Length == 0)
        {
            var index = queued;
            queued = -1;
            Listen(index);
        }
        EmitSignal(SignalName.Stopped, error);
    }

    public override void _ExitTree()
    {
        exiting = true;
        pattern?.Cancel();
        if (!ownsOutput) return;
        try { (stopping ?? player.StopAsync()).GetAwaiter().GetResult(); }
        catch (Exception ex) { GD.PushWarning(ex.Message); }
    }
}
#endif
