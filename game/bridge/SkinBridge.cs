using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

public abstract partial class SkinBridge : Node
{
    [Signal] public delegate void LoadedEventHandler(Godot.Collections.Array items, int keys, string selected,
        float cut, string notice, Godot.Collections.Dictionary display, string[] variants);
    [Signal] public delegate void ConfigurationsFoundEventHandler(string path, string[] ids, string[] labels);
    [Signal] public delegate void LocalImportedEventHandler(int added, int duplicates, string[] errors);
    [Signal] public delegate void FinishedEventHandler(string error);
    [Export] public SkinField Preview { get; set; } = null!;
    private SkinSession session = null!;
    internal SkinSession Session => session;
    internal bool IsBusy => busy;
    private readonly CancellationTokenSource lifetime = new();
    private bool busy;
    private readonly HashSet<Task> workers = new();

    internal async Task<T> Worker<T>(Func<CancellationToken, T> action, CancellationToken token)
    {
        var work = Task.Run(() => action(token), token);
        workers.Add(work);
        try { return await work; }
        finally { workers.Remove(work); }
    }

    protected void Bind(SkinSession value) => session = value;
    public void OpenLibrary() => Run(session.Open);
    public bool CanImportLocal() => session.CanImportLocal;
    public void ImportLocal() => Run(t => session.ImportLocal(t));
    public void ImportFiles(string[] paths) => Run(t => session.ImportLocal(t, paths));
    public void ImportSkin(string path, string configuration = "")
    {
        (string Id, string Label)[] choices = [];
        Run(t =>
        {
            var result = session.Import(path, configuration.Length == 0 ? null : configuration, t);
            choices = result.Choices;
            return result.View;
        }, () => EmitSignal(SignalName.ConfigurationsFound, path, choices.Select(c => c.Id).ToArray(),
            choices.Select(c => c.Label).ToArray()));
    }
    public void SwitchMode(int keys) => Run(t => session.SwitchMode(keys, t));
    public void SelectSkin(string id) => Run(t => session.Select(id.Length == 0 ? Guid.Empty : Guid.Parse(id), t));
    public void RemoveSkin() => Run(session.RemoveCurrent);
    public void SaveDisplay(float cut, int top, int bottom, bool center, bool plain, int variant, bool muteHits) =>
        Run(_ => { session.SetDisplay(cut, new(top, bottom, center, plain, variant, muteHits)); return null; });

    private async void Run(Func<CancellationToken, SkinView?> action, Action? withoutView = null)
    {
        if (busy) return;
        busy = true;
        string error = "";
        var token = lifetime.Token;
        try
        {
            var view = await Worker(action, token);
            if (token.IsCancellationRequested) return;
            if (view == null)
            {
                withoutView?.Invoke();
                return;
            }
            var layout = view.OnDeckPage ? (view.Selection with { Keys = view.Skin.Mode.Keys }).Layout : view.Selection.Layout;
            Preview.Apply(view.Skin, view.Selection.Cut, layout);
            var notice = view.Notice switch
            {
                SkinNotice.RestoredDefault => "skins.restored",
                SkinNotice.MissingNotes => "skins.missing_notes",
                SkinNotice.InterfaceOnly => "skins.interface_only",
                SkinNotice.MissingBodies => "skins.missing_bodies",
                _ => ""
            };
            Guid id = view.OnDeckPage ? view.Skin.Id : view.Selection.Selected;
            EmitSignal(SignalName.Loaded, SkinPresentation.Items(view.Installed), view.OnDeckPage ? 0 : view.Selection.Keys,
                id == Guid.Empty ? "" : id.ToString(),
                view.Selection.Cut, notice, SkinPresentation.Display(view.Skin.Mode, layout),
                SkinPresentation.Variants(view.Skin.Mode));
            if (view.ImportReport is { } report)
                EmitSignal(SignalName.LocalImported, report.Added, report.Duplicates, report.Errors);
        }
        catch (Exception ex) { error = Runtime.FailureReason.Describe(ex); }
        finally
        {
            busy = false;
            if (!token.IsCancellationRequested) EmitSignal(SignalName.Finished, error);
        }
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        // Worker-local Godot images must be released before the engine tears down.
        foreach (var task in workers)
        {
            try { task.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { IssueLog.Warn(ex); }
        }
        lifetime.Dispose();
    }
}
