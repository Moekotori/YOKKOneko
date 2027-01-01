using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

// Pass the initial disk reads to the picker before retaining only the small shuffle queue.
public partial class HomeMusic : Node
{
    [Signal] public delegate void PickedEventHandler(Dictionary track);
    [Signal] public delegate void CoverReadyEventHandler(Texture2D cover);
    private readonly SongCovers covers = new();
    private CancellationTokenSource? loading;
    private HomeSongs? queue;
    private CachedSelection? prepare;
    internal IndexedChart? Current { get; private set; }

    public override void _Ready() =>
        covers.Loaded += (_, _, texture) => EmitSignal(SignalName.CoverReady, texture);

    public void PrepareSelection(SongCatalog catalog) => prepare = catalog.Prepare();

    public Dictionary TakePreview(SongPreview preview)
    {
        if (preview.TakeForHome() is not { } song) return new();
        Reset();
        if (song.Builtin)
            return new() { ["file"] = Path.GetFileName(song.Chart.Audio!.Path) };
        return Select(song.Chart, song.Density);
    }

    public async void Move(int step)
    {
        if (loading != null) return;
        if (queue == null)
        {
            using var request = new CancellationTokenSource();
            loading = request;
            var directory = ProjectSettings.GlobalizePath("user://song-select");
            var current = Current;
            var cached = prepare;
            prepare = null;
            try
            {
                var tracks = cached != null ? await cached.StartAsync(directory) :
                    await Task.Run(() => HomeSongs.Read(directory, current, request.Token), request.Token);
                if (request.IsCancellationRequested) return;
                queue = tracks;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception error) { IssueLog.Warn(error); }
            finally { if (loading == request) loading = null; }
            if (request.IsCancellationRequested) return;
        }
        var track = queue?.Move(step);
        EmitSignal(SignalName.Picked, track == null ? new Dictionary() : Select(track, []));
    }

    private Dictionary Select(IndexedChart chart, byte[] density)
    {
        Current = chart;
        covers.Clear();
        var m = chart.Metadata;
        var track = new Dictionary
        {
            ["title"] = SongCatalog.Title(m), ["bpm"] = m.CommonBpm ?? m.InitialBpm ?? 0,
            ["peaks"] = density
        };
        if (covers.Get(0, false, chart) is { } texture) track["cover"] = texture;
        return track;
    }

    public void CancelPick()
    {
        loading?.Cancel();
        loading = null;
    }

    public void Reset()
    {
        CancelPick();
        covers.Clear();
        queue = null;
        Current = null;
    }

    public override void _ExitTree() => Reset();
}
