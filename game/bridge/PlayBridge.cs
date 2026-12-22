#if GODOT_WINDOWS
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Audio;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Runtime.Skins;
using YokkoNeko.Gameplay;

namespace YokkoNeko.Bridge;

public partial class PlayBridge : Node
{
    [Signal] public delegate void StateChangedEventHandler(string state, string message);
    private readonly CancellationTokenSource lifetime = new();
    private Task? pending;
    private string destination = "";
    private PlayFiles? files;
    private SongCatalog catalog = null!;
    private int chartIndex;
    private bool firstStart;
    private PlaySession? session;
    private AudioSession audio = null!;
    internal PlaySession? Live { get; private set; }
    private SkinSession? skins;
    private PlayField? field;
    private (PreparedSkin? Skin, float Cut, SkinLayout Layout) prepared;

    [Export] public ModBridge? ModSelector { get; set; }

    public void BindSkins(SkinBridge library, PlayField target)
    {
        skins = library.Session;
        field = target;
    }

    public override void _Ready() => SetProcess(false);

    public void StartChart(AudioBridge output, SongCatalog catalog, int index, int mode, string device, int hz, int frames)
    {
        audio = output.Session;
        this.catalog = catalog;
        chartIndex = index;
        firstStart = true;
        var chart = catalog.Selected(index);
        var mods = ModSelector?.Active;
        Submit("prepared", async token =>
        {
            files = PlayFiles.Open(chart, token);
            session = new(files.Chart, audio, new(files.AudioPath, (AudioBackendKind)mode, device, hz, frames), mods);
            prepared = skins?.PrepareRound(session.Chart.Keys, token) ?? default;
            await session.PrepareSoundsAsync(skins, prepared.Skin?.Mode, token, files.SamplePaths).ConfigureAwait(false);
        });
    }

    public void Restart(bool resume) => Submit("playing", token => session!.StartAsync(resume, token));

    public void PauseRound()
    {
        if (Live?.TryPause(false) == true) Stop("paused");
    }

    public int PausesLeft() => Live?.PausesLeft ?? int.MaxValue;
    public void LostFocus()
    {
        if (Live?.TryPause(true) == true) Stop("paused");
    }

    public void Leave()
    {
        if (pending == null) Stop("select");
    }

    private void Stop(string state) => Submit(state, async _ =>
    {
        if (session != null) await session.StopAsync().ConfigureAwait(false);
        if (state == "select")
        {
            if (session != null) await session.ReleaseSoundsAsync().ConfigureAwait(false);
            ReleaseFiles();
        }
    });

    private void ReleaseFiles()
    {
        session = null;
        files?.Dispose();
        files = null;
    }

    private void Submit(string next, Func<CancellationToken, Task> action)
    {
        if (pending != null) throw new InvalidOperationException("Play command already pending");
        Live = null;
        destination = next;
        var token = lifetime.Token;
        pending = Task.Run(() => action(token), token);
        SetProcess(true);
        EmitSignal(SignalName.StateChanged, "loading", "");
    }

    internal void InputAt(long at, int lane, bool down) => Tick(at, lane, down);

    private void Tick(long at, int lane = -1, bool down = false)
    {
        if (Live == null) return;
        try
        {
            Live.Tick(at, Stopwatch.Frequency, lane, down);
            if (Live.Finished) Stop("results");
        }
        catch (Exception ex)
        {
            Live = null;
            SetProcess(false);
            EmitSignal(SignalName.StateChanged, "error", ex.Message);
        }
    }

    public override void _Process(double delta)
    {
        if (pending == null)
        {
            Tick(Stopwatch.GetTimestamp());
            return;
        }
        if (!pending.IsCompleted) return;
        string error = pending.Exception?.GetBaseException().Message ?? "";
        pending = null;
        if (error.Length != 0) destination = "error";
        if (destination == "prepared")
        {
            // GPU upload precedes the audio lead-in. Restarts reuse the field's textures.
            field?.PrepareSkin(prepared.Skin, prepared.Cut, prepared.Layout);
            prepared = default;
            Restart(false);
            return;
        }
        if (destination == "playing")
        {
            Live = session;
            if (firstStart) catalog.Started(chartIndex);
            firstStart = false;
        }
        if (destination == "results" && session is { Mods.IsAutomation: false, Judge.Failed: false })
        {
            var result = session.Judge.Result;
            var key = YokkoNeko.Library.Selection.SongHistory.Identity(catalog.Selected(chartIndex));
            catalog.History.Record(new(key, session.Judge.Score, result.Accuracy, result.MaxCombo,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds(), string.Join(" ", session.Mods.Acronyms)));
        }
        SetProcess(Live != null);
        EmitSignal(SignalName.StateChanged, destination, error);
    }

    public Godot.Collections.Dictionary Results()
    {
        var result = session!.Judge.Result;
        return new()
        {
            ["failure"] = session.Judge.Health.Failed.ToString(), ["mods"] = string.Join("  ", session.Mods.Acronyms),
            ["multiplier"] = session.Mods.ScoreMultiplier, ["fingerprint"] = session.Mods.Fingerprint,
            ["score"] = session.Judge.Score, ["accuracy"] = result.Accuracy * 100,
            ["combo"] = result.MaxCombo, ["perfect"] = result.Perfect, ["great"] = result.Great,
            ["good"] = result.Good, ["miss"] = result.Miss
        };
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        try { pending?.GetAwaiter().GetResult(); }
        catch (Exception ex) { GD.PushWarning(ex.Message); }
        try
        {
            if (session != null)
            {
                session.StopAsync().AsTask().GetAwaiter().GetResult();
                session.ReleaseSoundsAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        finally
        {
            ReleaseFiles();
            lifetime.Dispose();
        }
    }
}
#endif
