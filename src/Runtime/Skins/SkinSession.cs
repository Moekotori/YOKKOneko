using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Skins;

public sealed record SkinInfo(Guid Id, string Name, string Author, string Format, int[] Keys)
{
    public int DeckKeys { get; init; }
    public bool Supports(SkinTarget chart) => Keys.Contains(chart.Keys) && (DeckKeys == 0
        ? chart.Keys is 4 or 7 : chart.Bms.Keys == DeckKeys);
}
public readonly record struct SkinLayout(int Top = 0, int Bottom = 0, bool Center = false,
    bool Plain = false, int Variant = 0, bool MuteHits = false, int Tilt = 0)
{
    // Zero keeps the skin's stage. Positive values select the existing one-based key sets.
    public const int HideStageCover = -1;

    public LaneCover? Cover(SkinMode mode) => mode.Covers is { } covers && Variant > 0 &&
        Variant <= covers.Length ? covers[Variant - 1] : null;

    public Sprite? KeyImage(SkinMode mode, int i, bool down)
    {
        var lane = mode.Lanes[i];
        var cover = Cover(mode);
        return down ? cover?.Pressed[i] ?? lane.Pressed ?? lane.Key : cover?.Idle[i] ?? lane.Key;
    }

    public SkinLayout Limited()
    {
        int top = Math.Clamp(Top, 0, 90);
        return this with { Top = top, Bottom = Math.Clamp(Bottom, 0, 90 - top),
            Tilt = Math.Clamp(Tilt, 0, 85), Variant = Variant < HideStageCover ? 0 : Variant };
    }
}

public sealed record SkinPixels(int Width, int Height, byte[][] Strips);
public sealed record PreparedSkin(SkinMode Mode, Dictionary<int, SkinPixels> Images)
{
    public ManiaDisplay? Mania { get; init; }
    public BmsLayout DeckLayout { get; init; }
    public string[]? ImageNames { get; init; }
    // Bundled skins have their own layout identity, but no installed sound package.
    public Guid Id { get; init; }
    public Guid PackageId { get; init; }
    public BmsArtwork? Bms { get; init; }
    public Func<Action<ActorClock, ActorOverride[]>>? CreateActorUpdate { get; init; }
}
public enum SkinNotice { None, RestoredDefault, MissingNotes, InterfaceOnly, MissingBodies }
public sealed record SkinView(SkinSelection Selection, SkinInfo[] Installed, PreparedSkin Skin, SkinNotice Notice,
    SkinImportReport? ImportReport = null)
{
    public bool OnDeckPage { get; init; }
    public float Cut => Selection.Trim(Skin.Mode.Keys, OnDeckPage);
    public SkinLayout Layout => Selection.Display(Skin.Mode.Keys, OnDeckPage);
}
// Song selection only needs layout metadata. Do not load the playable notes to browse skins.
public readonly record struct SkinTarget(int Keys, BmsLayout Bms = default, BmsHoldMode HoldMode = default)
{
    public string Label => Bms == default ? $"{Keys}K" : Bms.Label;
    public static implicit operator SkinTarget(PlayChart chart) => new(chart.Keys, chart.Bms, chart.HoldMode);
}
public sealed record RoundSkinPreview(SkinTarget Chart, Guid Id, PreparedSkin? Skin, float Cut, SkinLayout Layout);
public sealed record SkinImportReport(int Added, int Duplicates, string[] Errors);

public interface ISkinStore
{
    SkinSelection Restore();
    void Save(SkinSelection selection);
    SkinInfo[] List();
    (SkinInfo? Installed, (string Id, string Label)[] Choices) Install(string path, string? configuration, CancellationToken token);
    PreparedSkin Prepare(Guid id, int keys, CancellationToken token);
    // The first bundled theme is the initial choice and recovery skin for 4K / 7K.
    IReadOnlyList<SkinInfo> NoteThemes { get; }
    IReadOnlyList<SkinInfo> BmsThemes { get; }
    PreparedSkin PrepareBms(Guid id, BmsLayout layout, BmsHoldMode holds, CancellationToken token);
    ISkinSounds OpenSounds(Guid id, CancellationToken token);
    bool CanExport { get; }
    void Export(Guid id, int keys, SkinLayout layout, string path, CancellationToken token);
    void Remove(Guid id);
}

// Commands are serialized by the caller. Only commit selection after a successful load.
public sealed class SkinSession(ISkinStore store, Func<string[]?, CancellationToken, SkinImportReport>? importLocal = null,
    Func<string, string, CancellationToken, (SkinInfo Item, bool Added)>? importActive = null,
    Func<string, string[], CancellationToken, SkinImportReport>? importCatalog = null)
{
    private SkinSelection? current;
    private BmsSkinBrowser? deckPage;
    private SkinSelection Current
    {
        get
        {
            if (Volatile.Read(ref current) is { } saved) return saved;
            var restored = store.Restore();
            return Interlocked.CompareExchange(ref current, restored, null) ?? restored;
        }
    }
    public SkinTarget MenuTarget => new(Current.Keys);

    public async Task<SkinSoundBank?> BindSoundsAsync(PreparedSkin skin, IPreparedAudioSamplePlayback output,
        CancellationToken token, string[]? chartPaths = null)
    {
        if (skin.PackageId == Guid.Empty || Current.Display(skin.Mode.Keys, skin.DeckLayout != default).MuteHits) return null;
        try
        {
            using var files = store.OpenSounds(skin.PackageId, token);
            if (files.Paths.Count == 0) return null;
            var bank = new SkinSoundBank(output, skin.Mode.LayeredSounds);
            await bank.BindAsync(files, token, chartPaths).ConfigureAwait(false);
            return bank;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private readonly record struct SkinAppearance(Guid Id, float Cut, SkinLayout Layout);

    private SkinAppearance Appearance(SkinTarget chart, SkinSelection choice)
    {
        var mode = choice with { Keys = chart.Keys };
        var cut = choice.Trim(chart.Keys, chart.Bms != default);
        return chart.Bms == default
            ? new(chart.Keys is 4 or 7 ? mode.Selected : Guid.Empty, cut, mode.Layout)
            : new(choice.Bms.Selected(chart) ?? store.BmsThemes[0].Id, cut, choice.Display(chart.Keys, true));
    }

    private (PreparedSkin? Skin, float Cut, SkinLayout Layout) LoadRound(SkinTarget chart, Guid id,
        SkinAppearance choice, CancellationToken token)
    {
        var layout = choice.Layout;
        if (id == Guid.Empty) return (null, choice.Cut, layout);
        if (chart.Bms != default)
            return (store.PrepareBms(id, chart.Bms, chart.HoldMode, token) with { DeckLayout = chart.Bms }, choice.Cut, layout);
        if (chart.Keys is not (4 or 7)) throw new InvalidDataException("issue.skin.layout");
        return (store.Prepare(id, chart.Keys, token), choice.Cut, layout);
    }

    public (PreparedSkin? Skin, float Cut, SkinLayout Layout) PrepareRound(SkinTarget chart, CancellationToken token)
        => PrepareRound(chart, Appearance(chart, Current), token);

    private PreparedSkin? RecoverNotes(int keys, Guid failed, CancellationToken token)
    {
        var fallback = store.NoteThemes[0];
        if (failed == fallback.Id || !fallback.Keys.Contains(keys)) return null;
        try { return store.Prepare(fallback.Id, keys, token); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // The original stage is drawable even if the bundled texture cannot be decoded.
            return null;
        }
    }

    private (PreparedSkin? Skin, float Cut, SkinLayout Layout) PrepareRound(SkinTarget chart, SkinAppearance choice, CancellationToken token)
    {
        try { return LoadRound(chart, choice.Id, choice, token); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // A damaged optional skin must not prevent the song from starting.
            if (chart.Bms != default && choice.Id != store.BmsThemes[0].Id)
                return LoadRound(chart, store.BmsThemes[0].Id, choice with { Layout = choice.Layout with { Variant = 0 } }, token);
            if (chart.Bms != default) return LoadRound(chart, Guid.Empty, choice, token);
            return (RecoverNotes(chart.Keys, choice.Id, token), choice.Cut, choice.Layout with { Variant = 0 });
        }
    }

    // Layouts can be copied across key counts without loading the source artwork.
    public SkinInfo[] HudCatalog() => [.. store.NoteThemes, .. store.BmsThemes, .. store.List()];
    public SkinInfo[] BrowserChoices(SkinView view) => view.OnDeckPage
        ? view.Installed : [.. store.NoteThemes, .. view.Installed];
    public Guid Selected(SkinTarget chart) => Appearance(chart, Current).Id;

    public (SkinInfo[] Items, Guid Selected) RoundChoices(SkinTarget chart)
    {
        var items = store.List().Where(item => item.Supports(chart)).ToArray();
        if (chart.Bms != default) items = [.. store.BmsThemes.Where(theme => theme.Keys.Contains(chart.Keys)), .. items];
        else items = [.. store.NoteThemes.Where(theme => theme.Supports(chart)), .. items];
        return (items, Selected(chart));
    }

    // The editor can audition a bundled BMS stage without a loaded BMS chart.
    // Keep the real layout (including scratches and DP) when editing from pause.
    public RoundSkinPreview PreviewHud(SkinTarget chart, Guid? requested, CancellationToken token)
    {
        if (chart.Bms == default && requested is { } id &&
            HudCatalog().FirstOrDefault(theme => theme.Id == id && theme.Keys.Contains(chart.Keys) &&
                (theme.Format == "BMS" || theme.DeckKeys > 0)) is { } item)
        {
            // The HUD picker reports playable columns, including manual
            // turntables. BmsLayout expects the key count without them.
            var deck = chart.Keys switch
            {
                5 or 6 or 8 => new BmsLayout(chart.Keys - 1, true),
                12 or 16 => new BmsLayout(chart.Keys - 2, true),
                _ => new BmsLayout(chart.Keys, false)
            };
            chart = chart with { Bms = item.DeckKeys > 0
                ? new BmsLayout(item.DeckKeys, chart.Keys == item.Keys[0] && item.DeckKeys != 9) : deck };
        }
        return PreviewRound(chart, requested, token);
    }

    public RoundSkinPreview PreviewRound(SkinTarget chart, Guid? requested, CancellationToken token)
    {
        var choice = Appearance(chart, Current);
        var currentId = choice.Id;
        if (requested == Guid.Empty)
            requested = chart.Bms != default ? store.BmsThemes[0].Id :
                chart.Keys is 4 or 7 ? store.NoteThemes[0].Id : Guid.Empty;
        var prepared = requested.HasValue ? LoadRound(chart, requested.Value, choice, token) : PrepareRound(chart, choice, token);
        var id = prepared.Skin?.Id ?? Guid.Empty;
        var layout = id == currentId ? prepared.Layout : prepared.Layout with { Variant = 0 };
        return new(chart, id, prepared.Skin, prepared.Cut, layout);
    }

    // Only the confirmed draft is saved. Keep the library's browsed mode and its package-specific cover.
    public void ApplyRound(RoundSkinPreview draft, float cut, SkinLayout layout, CancellationToken token)
    {
        if (!float.IsFinite(cut)) throw new ArgumentOutOfRangeException(nameof(cut), "issue.skin.cut");
        var keys = draft.Chart.Keys;
        var next = Current with { Keys = keys };
        if (draft.Chart.Bms != default)
        {
            var bms = draft.Skin?.Bms != null && !store.BmsThemes.Any(t => t.Id == draft.Id)
                ? next.Bms.SetMode(draft.Chart.Bms.Keys, draft.Id)
                : next.Bms.SetMode(draft.Chart.Bms.Keys, null).Choose(keys, draft.Id, layout.Variant);
            next = next with { Bms = bms };
        }
        else if (keys is 4 or 7) next = next.Choose(draft.Id);
        token.ThrowIfCancellationRequested();
        Save(next.WithDisplay(cut, layout, draft.Chart.Bms != default) with { Keys = Current.Keys });
    }

    public (PreparedSkin? Skin, float Cut, SkinLayout Layout) SelectRound(PlayChart chart, Guid id, CancellationToken token)
    {
        var draft = PreviewRound(chart, id, token);
        ApplyRound(draft, draft.Cut, draft.Layout, token);
        return (draft.Skin, draft.Cut, draft.Layout);
    }

    public SkinView Open(CancellationToken token) => Load(Current, token, recover: true);

    public SkinImportReport ImportCatalog(string source, string[] entries, CancellationToken token) =>
        importCatalog?.Invoke(source, entries, token) ?? throw new NotSupportedException("issue.skin.local");

    public SkinInfo PrepareActive(string path, string id, CancellationToken token)
    {
        if (importActive == null) throw new NotSupportedException("issue.skin.local");
        var (item, added) = importActive(path, id, token);
        try
        {
            foreach (int keys in item.Keys) store.Prepare(item.Id, keys, token);
            token.ThrowIfCancellationRequested();
            return item;
        }
        catch
        {
            if (added) store.Remove(item.Id);
            throw;
        }
    }

    // An explicit sync can re-enable following after a local 7K skin change.
    public void ChooseActive(SkinInfo item, bool manual = false)
    {
        var next = Current;
        foreach (int keys in item.Keys)
            if (keys != 7 || manual || !next.ManualSeven)
                next = (next with { Keys = keys }).Choose(item.Id, local: false);
        Save(next with { Keys = Current.Keys });
    }

    public bool CanImportLocal => importLocal != null;
    public SkinView ImportLocal(CancellationToken token, string[]? paths = null)
    {
        if (importLocal == null) throw new NotSupportedException("issue.skin.local");
        var report = importLocal(paths, token);
        return Open(token) with { ImportReport = report };
    }
    private SkinView DeckPage(SkinSelection selection, Guid? requested, CancellationToken token)
    {
        var page = new BmsSkinBrowser(store);
        var view = page.Open(selection, requested, token);
        Save(view.Selection);
        deckPage = page;
        return view;
    }

    public SkinView SwitchMode(int keys, CancellationToken token) =>
        keys == 0 ? DeckPage(Current, null, token) : Load(Current with
        {
            Keys = keys is 4 or 7 ? keys : throw new ArgumentOutOfRangeException(nameof(keys), "issue.skin.mode_count")
        }, token, recover: true);
    public SkinView Select(Guid id, CancellationToken token) => deckPage != null
        ? DeckPage(Current, id == Guid.Empty ? store.BmsThemes[0].Id : id, token)
        : Load(Current.Choose(id == Guid.Empty ? store.NoteThemes[0].Id : id), token);

    public (SkinView? View, (string Id, string Label)[] Choices) Import(string path, string? configuration, CancellationToken token)
    {
        var (info, choices) = store.Install(path, configuration, token);
        if (info == null) return (null, choices);
        var next = Current with { Keys = info.Keys.Contains(Current.Keys) ? Current.Keys : info.Keys[0] };
        try { return (info.DeckKeys > 0 ? DeckPage(Current, info.Id, token) : Load(next.Choose(info.Id), token), []); }
        catch { store.Remove(info.Id); throw; }
    }

    public bool CanExport => store.CanExport;

    public void ExportCurrent(Guid expected, int keys, string path, CancellationToken token)
    {
        var choice = Current;
        if (deckPage != null || keys is not (4 or 7) || expected == Guid.Empty ||
            choice.Keys != keys || choice.Selected != expected)
            throw new InvalidOperationException("issue.skin.layout");
        store.Export(expected, keys, choice.Layout, path, token);
    }

    public SkinView RemoveCurrent(CancellationToken token)
    {
        if (deckPage != null) return DeckPage(deckPage.Remove(Current, token), null, token);
        var id = Current.Selected;
        if (id == Guid.Empty || store.NoteThemes.Any(t => t.Id == id))
            throw new InvalidOperationException("issue.skin.builtin");
        token.ThrowIfCancellationRequested();
        store.Remove(id);
        var fallback = store.NoteThemes[0].Id;
        var cleared = Current.Choose(fallback, local: false) with { Bms = Current.Bms.Forget(id) };
        if (cleared.Four == id || cleared.Seven == id)
        {
            var other = cleared with { Keys = cleared.Keys == 4 ? 7 : 4 };
            cleared = other.Choose(fallback, local: false) with { Keys = cleared.Keys };
        }
        return Load(cleared, token, recover: true);
    }

    public void SetDisplay(float cut, SkinLayout layout)
    {
        if (!float.IsFinite(cut)) throw new ArgumentOutOfRangeException(nameof(cut), "issue.skin.cut");
        var mode = deckPage == null ? Current : Current with { Keys = deckPage.Lanes };
        Save(mode.WithDisplay(cut, layout, deckPage != null) with { Keys = Current.Keys });
    }

    private void Save(SkinSelection next)
    {
        if (current != next) store.Save(next);
        Volatile.Write(ref current, next);
    }

    private SkinView Load(SkinSelection next, CancellationToken token, bool recover = false)
    {
        var installed = store.List();
        PreparedSkin? skin = null;
        var notice = SkinNotice.None;
        if (next.Selected != Guid.Empty)
        {
            try { skin = store.Prepare(next.Selected, next.Keys, token); }
            catch (Exception ex) when (recover && ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                skin = RecoverNotes(next.Keys, next.Selected, token);
                next = next.Choose(skin?.Id ?? Guid.Empty, local: false);
                notice = SkinNotice.RestoredDefault;
            }
        }
        skin ??= new(SkinMode.Default(next.Keys), new());
        if (skin.Mode.InterfaceOnly)
            notice = SkinNotice.InterfaceOnly;
        else if (skin.Mode.Lanes.Any(l => l.Tap == null) && next.Selected != Guid.Empty)
            notice = SkinNotice.MissingNotes;
        else if (skin.Mode.Lanes.Any(l => l.Body == null && l.ActiveBody == null) && next.Selected != Guid.Empty)
            notice = SkinNotice.MissingBodies;
        token.ThrowIfCancellationRequested();
        Save(next);
        deckPage = null;
        return new(next, installed.Where(item => item.DeckKeys == 0).ToArray(), skin, notice);
    }
}
