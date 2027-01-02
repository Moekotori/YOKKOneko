using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

public partial class LibraryInventory : Node
{
    [Signal] public delegate void CountedEventHandler(int index, Dictionary summary);
    [Signal] public delegate void JacketLoadedEventHandler(int index, Texture2D texture);
    private readonly LibraryJackets jackets = new();
    private CancellationTokenSource? pending;
    private bool refreshQueued;

    public LibraryInventory() => jackets.Loaded += (id, art) => EmitSignal(SignalName.JacketLoaded, id, art);

    public void SelectSource(int index) => jackets.Select(index);

    public void LoadSources(SongCatalog catalog, int selected)
    {
        Cancel();
        jackets.Select(selected);
        Count(catalog, false, selected);
    }

    public void RefreshMounted(SongCatalog catalog)
    {
        if (pending != null) refreshQueued = true;
        else Count(catalog, true);
    }

    private async void Count(SongCatalog catalog, bool refresh, int first = 0)
    {
        using var request = new CancellationTokenSource();
        pending = request;
        var directory = ProjectSettings.GlobalizePath("user://song-select");
        var mounted = catalog.Mounted;
        var paths = catalog.Folders();
        var active = catalog.ActiveSource();
        // Give each root an equal chance to supply the overview without waiting for every index.
        var order = new int[paths.Length];
        for (int i = 0; i < order.Length; i++) order[i] = (i + Math.Max(first, 0)) % paths.Length;
        if (first < 0) Random.Shared.Shuffle(order);
        try
        {
            // Read one snapshot at a time so inactive libraries do not accumulate in memory.
            foreach (int i in order)
            {
                var path = paths[i];
                if (refresh && active != LibrarySources.All && active != path) continue;
                var data = new Dictionary();
                try
                {
                    var row = await Task.Run(() => SourceSummary.Read(directory, path, mounted, request.Token), request.Token);
                    if (request.IsCancellationRequested) return;
                    data["songs"] = row.Songs;
                    data["charts"] = row.Charts;
                    data["widths"] = row.Keys;
                    data["dp"] = row.Double;
                    data["formats"] = row.Formats;
                    data["downloads"] = row.Downloads;
                    data["offline"] = row.Offline;
                    data["watching"] = catalog.WatchingSource(path);
                    jackets.Add(i, row.Artwork);
                }
                catch (Exception e)
                {
                    if (request.IsCancellationRequested) return;
                    IssueLog.Warn(e);
                }
                EmitSignal(SignalName.Counted, i, data);
                if (request.IsCancellationRequested) return;
            }
        }
        finally
        {
            if (pending == request)
            {
                pending = null;
                if (refreshQueued)
                {
                    refreshQueued = false;
                    Count(catalog, true);
                }
            }
        }
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
        refreshQueued = false;
        jackets.Clear();
    }

    public override void _ExitTree() => Cancel();
}
