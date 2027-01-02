using System;
using System.Threading;
using System.Threading.Tasks;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

public partial class SongSkins : ChartSkins
{
    private readonly CancellationTokenSource lifetime = new();
    private Task? pending;
    private SkinTarget target;

    public void SelectChart(SongCatalog catalog, int index) => target = Target(catalog, index);

    public string SelectedSkinId(int index, SongCatalog catalog)
    {
        var selected = Target(catalog, index);
        if (selected.Keys == 0) return "";
        var id = Skins.Selected(selected);
        return id == Guid.Empty ? "" : id.ToString();
    }

    private static SkinTarget Target(SongCatalog catalog, int index)
    {
        if ((uint)index >= (uint)catalog.Charts.Length) return default;
        var metadata = catalog.Selected(index).Metadata;
        var bms = metadata.Bms(catalog.AutoScratch);
        return new(bms == default ? metadata.PlayKeys : bms.Lanes, bms);
    }

    protected override async void Run(Action<SkinTarget, CancellationToken> work, Action<string> done)
    {
        var token = lifetime.Token;
        var requested = target;
        string error = "";
        try
        {
            pending = Task.Run(() => work(requested.Keys == 0 ? Skins.MenuTarget : requested, token), token);
            await pending;
        }
        catch (Exception ex) { error = Runtime.FailureReason.Describe(ex); }
        finally { pending = null; }
        if (!token.IsCancellationRequested) done(error);
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        // Finish worker-local Godot image disposal before shutting down the engine.
        try { pending?.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { IssueLog.Warn(ex); }
        lifetime.Dispose();
    }
}
