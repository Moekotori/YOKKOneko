using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

// Opened on demand. Keep the exact chart/mod projection alive only for the
// worker. Selection changes and sheet dismissal invalidate pending results.
public partial class SectionBridge : Node
{
    [Signal] public delegate void LoadedEventHandler(Dictionary profile);
    private CancellationTokenSource? pending;

    public async void Read(SongCatalog catalog, int index)
    {
        Cancel();
        using var request = pending = new();
        var source = catalog.Stars;
        var calculator = catalog.Pressure;
        var history = catalog.History;
        var store = new ReplayStore(ProjectSettings.GlobalizePath("user://song-select"));
        try
        {
            var identity = SongHistory.Identity(catalog.Selected(index));
            await history.FlushAsync();
            var (study, heat) = await Task.Run(() =>
            {
                var result = source.Study(index, calculator, history, store, request.Token);
                try { return (result, history.Attempts.Project(identity, result.Chart)); }
                catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
                {
                    return (result, (AttemptHeat.Counts[]?)null);
                }
            }, request.Token);
            if (pending != request || request.IsCancellationRequested) return;
            EmitSignal(SignalName.Loaded, source == catalog.Stars ? Pack(study.Chart, study.Misses, heat) : new Dictionary());
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (pending == request)
            {
                IssueLog.Warn(e);
                EmitSignal(SignalName.Loaded, new Dictionary());
            }
        }
        finally { if (pending == request) pending = null; }
    }

    private static Dictionary Pack(SectionStudy study, MissMap.Section[]? misses, AttemptHeat.Counts[]? heat)
    {
        var hotspots = new Array<Vector3I>();
        if (heat != null)
            for (int i = 0; i < heat.Length; i++)
                if (heat[i] != default) hotspots.Add(new(i, heat[i].Failures, heat[i].Retries));
        var marks = new Array<Vector3I>();
        if (misses != null)
            foreach (var section in misses) marks.Add(new(section.FirstMs, section.LastMs, section.Count));
        var axes = new Array<Dictionary>();
        if (study.Pressure != null)
            foreach (var trace in study.Pressure.Axes) axes.Add(Pack(trace));
        return new()
        {
            ["heat"] = hotspots, ["heat_error"] = heat == null,
            ["keys"] = study.Keys, ["rate"] = study.Rate, ["unscaled"] = study.Unscaled,
            ["origin"] = study.OriginMs, ["end"] = study.EndMs, ["step"] = study.StepMs,
            ["bins"] = study.Bins, ["axes"] = axes,
            ["has_replay"] = misses != null, ["misses"] = marks,
            ["lanes"] = new Array<Dictionary> { Pack(study.Heads), Pack(study.Chords),
                Pack(study.Repeats), Pack(study.Held), Pack(study.Releases) }
        };
    }

    private static Dictionary Pack(SectionTrace trace) => new()
    {
        ["left"] = trace.Left, ["middle"] = trace.Middle, ["right"] = trace.Right
    };

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }
    public override void _ExitTree() => Cancel();
}
