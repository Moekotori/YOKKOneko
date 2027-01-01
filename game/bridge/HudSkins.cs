using System;
using System.Threading;
using Godot;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

// A read-only browser. Rapid changes keep only the newest request and never
// decode two skin packages concurrently or write to the player's selection.
public partial class HudSkins : Node
{
    [Signal] public delegate void ListedEventHandler(Godot.Collections.Array items, string active);
    [Signal] public delegate void PresentedEventHandler(string id, bool plain, bool failed);
    private readonly record struct Request(SkinTarget Chart, Guid? Id, PlayField? Shared);
    private Godot.Collections.Array? catalog;
    private SkinBridge library = null!;
    private HudSample sample = null!;
    private (SkinTarget Chart, PlayField Field)? paused;
    private Request? next;
    private CancellationTokenSource? worker;
    private int listedKeys;

    public void Bind(SkinBridge source, HudSample field, PlayBridge? play)
    {
        library = source;
        sample = field;
        paused = play?.PausedAppearance;
    }

    private static string Id(Guid id) => id == Guid.Empty ? "" : id.ToString();

    public void ShowSkin(int keys, string id)
    {
        // Switching away clears the browser immediately, even if the next load
        // is cancelled before it can publish its list.
        if (listedKeys != keys) listedKeys = 0;
        var chart = paused is { } session && session.Chart.Keys == keys ? session.Chart : new SkinTarget(keys);
        Guid? requested = id == "active" ? null : Guid.TryParse(id, out var value) ? value : Guid.Empty;
        var shared = paused is { } live && live.Chart == chart &&
            (requested == null || live.Field.ActiveSkinId == requested) ? live.Field : null;
        next = new(chart, requested, shared);
        if (worker != null) worker.Cancel();
        else Load();
    }

    private async void Load()
    {
        while (next is { } request)
        {
            next = null;
            using var cancel = new CancellationTokenSource();
            worker = cancel;
            var token = cancel.Token;
            var target = request.Chart;
            var session = library.Session;
            Guid? playing = paused is { } live && live.Chart == target ? live.Field.ActiveSkinId : null;
            Guid selected = Guid.Empty;
            bool list = catalog == null;
            SkinInfo[]? items = null;
            bool failed = false;
            RoundSkinPreview? view = null;
            StageClearance? clearance = null;
            try
            {
                view = await library.Worker(t =>
                {
                    selected = playing ?? session.Selected(target);
                    if (list) items = session.HudCatalog();
                    t.ThrowIfCancellationRequested();
                    if (request.Shared != null) return new RoundSkinPreview(target, selected, null, 0, default);
                    var result = session.PreviewHud(target, request.Id, t);
                    clearance = StageClearance.Measure(result.Skin, result.Layout, t);
                    return result;
                }, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                IssueLog.Warn(ex);
                failed = true;
            }
            finally { worker = null; }
            if (token.IsCancellationRequested || !IsInsideTree()) continue;
            if (items != null) catalog = SkinPresentation.Items(items);
            if (listedKeys != target.Keys || items != null)
            {
                listedKeys = target.Keys;
                EmitSignal(SignalName.Listed, catalog ?? new Godot.Collections.Array(), Id(selected));
            }
            if (view != null)
            {
                try { sample.Preview(view, clearance, request.Shared); }
                catch (Exception ex)
                {
                    IssueLog.Warn(ex);
                    failed = true;
                }
            }
            if (failed || view == null)
            {
                view = new(target, Guid.Empty, null, 0, default);
                sample.Preview(view, null);
            }
            EmitSignal(SignalName.Presented, sample.HudSkinId(), sample.PlainHud,
                failed || request.Id == null && view.Id != selected);
        }
    }

    public override void _ExitTree()
    {
        next = null;
        worker?.Cancel();
        paused = null;
        catalog = null;
    }
}
