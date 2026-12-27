using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library.Selection;
using Row = Godot.Collections.Dictionary;

namespace YokkoNeko.Bridge;

public partial class RotationBridge : Node
{
    [Signal] public delegate void OfferedEventHandler(Godot.Collections.Array<Row> cards);
    private readonly List<int> played = [];
    private SongRotation? pool;
    private SongStars? projection;
    private CancellationTokenSource? pending;

    public void Visit(SongCatalog catalog, int index)
    {
        if (projection != catalog.Stars) Clear();
        projection = catalog.Stars;
        pool ??= catalog.Rotation();
        played.Add(index);
    }

    public bool Active() => pool != null;

    public async void Offer(SongCatalog catalog)
    {
        Cancel();
        if (pool is not { } rotation || projection != catalog.Stars) return;
        using var request = pending = new CancellationTokenSource();
        var visits = played.ToArray();
        var cards = new Godot.Collections.Array<Row>();
        try
        {
            var selected = await Task.Run(() => rotation.Offer(visits[^1], visits, request.Token), request.Token);
            if (pending != request || projection != catalog.Stars) return;
            foreach (var candidate in selected)
            {
                var row = catalog.ChartDetails(candidate.Index);
                row["reason"] = candidate.Reason;
                row["focus"] = candidate.Focus;
                cards.Add(row);
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (pending != request) return;
            IssueLog.Warn(error);
        }
        finally { if (pending == request) pending = null; }
        EmitSignal(SignalName.Offered, cards);
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
    }

    public void Clear()
    {
        Cancel();
        played.Clear();
        projection = null;
        pool = null;
    }

    public override void _ExitTree() => Clear();
}
