using Godot;
using System;
using System.Threading;
using System.Threading.Tasks;
using Godot.Collections;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

public partial class OsuSyncSource : Node
{
    [Signal] public delegate void FoundEventHandler(Array<Dictionary> sources, string problem);
    [Signal] public delegate void InspectedEventHandler(Dictionary profile, string problem);
    [Signal] public delegate void PreparedEventHandler(string problem);
    [Signal] public delegate void CatalogImportedEventHandler(int added, int duplicates, string[] errors, string problem);
    private CancellationTokenSource? pending;
    private SkinInfo? staged;
    private static string Directory => ProjectSettings.GlobalizePath("user://song-select");

    private static Dictionary Location(OsuProfileLocation location) => new()
    {
        ["client"] = location.Client == OsuClient.Lazer ? "osu!lazer" : "osu!stable",
        ["file"] = location.File, ["mount"] = location.Mount, ["mounted"] = location.Mounted
    };

    public async void Discover(string preferred)
    {
        Cancel();
        using var request = pending = new();
        Array<Dictionary> sources = [];
        string problem = "", directory = Directory;
        try
        {
            var results = await Task.Run(() => OsuProfileLocations.Find(directory, preferred, request.Token));
            if (request.IsCancellationRequested) return;
            foreach (var location in results) sources.Add(Location(location));
        }
        catch (Exception e) { problem = Runtime.FailureReason.Describe(e); }
        if (request.IsCancellationRequested) return;
        pending = null;
        EmitSignal(SignalName.Found, sources, problem);
    }

    public async void Inspect(string path, bool includeSkin, bool includeCatalog)
    {
        Cancel();
        using var request = pending = new();
        Dictionary result = new();
        string problem = "", directory = Directory;
#if GODOT_WINDOWS
        try
        {
            var (location, profile) = await Task.Run(() =>
            {
                var source = OsuProfileLocations.Describe(path, LibrarySources.Read(directory).Roots)
                    ?? throw new System.IO.InvalidDataException("issue.keys.source");
                return (source, OsuProfile.Read(source.File, request.Token, includeSkin, includeCatalog));
            });
            if (request.IsCancellationRequested) return;
            result = Location(location);
            Dictionary keys = new(), settings = new();
            foreach (var (id, row) in profile.Bindings) keys[id] = System.Array.ConvertAll(row, ShortcutImport.KeyCode);
            foreach (var (key, value) in profile.Settings) settings[key] = value;
            result["bindings"] = keys;
            result["settings"] = settings;
            result["speed"] = profile.Speed ?? 0;
            result["skin_error"] = profile.SkinProblem;
            result["catalog_error"] = profile.CatalogProblem;
            Dictionary catalog = new();
            foreach (var (entry, revision) in profile.Catalog) catalog[entry] = revision;
            result["catalog"] = catalog;
            result["skin"] = profile.Skin == null ? new Dictionary() : new Dictionary
            {
                ["name"] = profile.Skin.Name, ["id"] = profile.Skin.Id, ["path"] = profile.Skin.Path,
                ["revision"] = profile.Skin.Revision
            };
        }
        catch (Exception e) { problem = Runtime.FailureReason.Describe(e); }
#else
        await Task.CompletedTask;
        problem = "issue.system.unavailable";
#endif
        if (request.IsCancellationRequested) return;
        pending = null;
        EmitSignal(SignalName.Inspected, result, problem);
    }

    public async void ImportCatalog(SkinBridge library, string path, string[] entries)
    {
        Cancel();
        using var request = pending = new();
        string problem = "";
        SkinImportReport? report = null;
        try
        {
            if (library.IsBusy) throw new InvalidOperationException("issue.system.locked");
            var session = library.Session;
            report = await library.Worker(t => session.ImportCatalog(path, entries, t), request.Token);
        }
        catch (Exception e) { problem = Runtime.FailureReason.Describe(e); }
        if (request.IsCancellationRequested) return;
        pending = null;
        EmitSignal(SignalName.CatalogImported, report?.Added ?? 0, report?.Duplicates ?? 0, report?.Errors ?? [], problem);
    }

    public async void PrepareSkin(SkinBridge library, string path, string id)
    {
        Cancel();
        using var request = pending = new();
        string problem = "";
        try
        {
            if (library.IsBusy) throw new InvalidOperationException("issue.system.locked");
            var session = library.Session;
            var item = await library.Worker(t => session.PrepareActive(path, id, t), request.Token);
            if (request.IsCancellationRequested) return;
            staged = item;
        }
        catch (Exception e) { problem = Runtime.FailureReason.Describe(e); }
        if (request.IsCancellationRequested) return;
        pending = null;
        EmitSignal(SignalName.Prepared, problem);
    }

    // The caller checks menu state again after background decoding.
    public string ApplySkin(SkinBridge library, bool manual)
    {
        try
        {
            if (staged == null || library.IsBusy) return "issue.system.locked";
            library.Session.ChooseActive(staged, manual);
            return "";
        }
        catch (Exception e) { return Runtime.FailureReason.Describe(e); }
        finally { staged = null; }
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending = null;
        staged = null;
    }

    public override void _ExitTree() => Cancel();
}
