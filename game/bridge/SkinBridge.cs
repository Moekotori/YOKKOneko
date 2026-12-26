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
    [Signal] public delegate void MenuLoadedEventHandler(Godot.Collections.Dictionary art);
    [Signal] public delegate void ConfigurationsFoundEventHandler(string path, string[] ids, string[] labels);
    [Signal] public delegate void LocalImportedEventHandler(int added, int duplicates, string[] errors);
    [Signal] public delegate void FinishedEventHandler(string error);
    [Export] public SkinField Preview { get; set; } = null!;
    private SkinSession session = null!;
    internal SkinSession Session => session;
    private readonly CancellationTokenSource lifetime = new();
    private bool busy;
    private readonly HashSet<Task> workers = new();

    private async Task<T> Worker<T>(Func<CancellationToken, T> action, CancellationToken token)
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

    private readonly SkinTextures menu = new();
    internal MenuSoundBank? MenuSounds { get; private set; }
    private int revision;
    public async void RefreshMenu()
    {
        int generation = ++revision;
        var token = lifetime.Token;
        PreparedSkin? skin = null;
        MenuSoundBank? sounds = null;
        try { (skin, sounds) = await Worker(t => (session.PrepareMenu(t), session.MenuSounds()), token); }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) { GD.PushWarning(ex.Message); }
        if (token.IsCancellationRequested || generation != revision) return;
        MenuSounds = sounds;
        var art = new Godot.Collections.Dictionary();
        menu.Dispose();
        if (skin?.Mode.Menus is { } ui)
        {
            menu.Upload(skin);
            if (menu.Single(ui.Background) is { } background) art["background"] = background;
            if (menu.Single(ui.SongButton) is { } row) art["row"] = row;
            if (menu.Single(ui.Back, trim: true) is { } back) art["back"] = back;
            if (ui.ActiveText is uint active) art["active"] = new Color(active);
            if (ui.InactiveText is uint inactive) art["inactive"] = new Color(inactive);
            if (ui.Theme != null) MenuArtwork.Apply(art, menu, ui.Theme);
        }
        EmitSignal(SignalName.MenuLoaded, art);
    }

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
            var layout = view.Selection.Layout;
            Preview.Apply(view.Skin, view.Selection.Cut, layout);
            var display = new Godot.Collections.Dictionary
            {
                ["top"] = layout.Top, ["bottom"] = layout.Bottom, ["center"] = layout.Center,
                ["plain"] = layout.Plain, ["variant"] = layout.Variant, ["mute"] = layout.MuteHits,
                ["stage_cover"] = view.Skin.Mode.Top != null || view.Skin.Mode.Bottom != null ||
                    view.Skin.Mode.Stage?.TopCover != null || view.Skin.Mode.Stage?.BottomCover != null
            };
            var items = new Godot.Collections.Array();
            foreach (var info in view.Installed)
                items.Add(new Godot.Collections.Dictionary
                {
                    ["id"] = info.Id.ToString(), ["name"] = info.Name, ["author"] = info.Author,
                    ["format"] = info.Format, ["keys"] = info.Keys
                });
            var notice = view.Notice switch
            {
                SkinNotice.RestoredDefault => Tr("skins.restored"),
                SkinNotice.MissingNotes => Tr("skins.missing_notes"),
                SkinNotice.InterfaceOnly => Tr("skins.interface_only"),
                SkinNotice.MissingBodies => Tr("skins.missing_bodies"),
                _ => ""
            };
            EmitSignal(SignalName.Loaded, items, view.Selection.Keys,
                view.Selection.Selected == Guid.Empty ? "" : view.Selection.Selected.ToString(),
                view.Selection.Cut, notice, display,
                view.Skin.Mode.Covers?.Select(c => c.Name).ToArray() ?? Array.Empty<string>());
            if (view.ImportReport is { } report)
                EmitSignal(SignalName.LocalImported, report.Added, report.Duplicates, report.Errors);
        }
        catch (Exception ex) { error = ex.Message; }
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
            catch (Exception ex) { GD.PushWarning(ex.Message); }
        }
        menu.Dispose();
        lifetime.Dispose();
    }
}
