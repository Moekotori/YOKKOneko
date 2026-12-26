using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Skins;

public sealed record SkinInfo(Guid Id, string Name, string Author, string Format, int[] Keys);
public readonly record struct SkinLayout(int Top = 0, int Bottom = 0, bool Center = false,
    bool Plain = false, int Variant = 0, bool MuteHits = false)
{
    // Zero keeps the skin's stage. Positive values select the existing one-based key sets.
    public const int HideStageCover = -1;

    public SkinLayout Limited()
    {
        int top = Math.Clamp(Top, 0, 90);
        return this with { Top = top, Bottom = Math.Clamp(Bottom, 0, 90 - top), Variant = Variant < HideStageCover ? 0 : Variant };
    }
}

public sealed record SkinSelection(Guid Four = default, Guid Seven = default, int Keys = 4, float Cut = 0,
    SkinLayout Layout4 = default, SkinLayout Layout7 = default)
{
    public BmsSkinSelection Bms { get; init; }
    public Guid Selected => Keys == 7 ? Seven : Four;
    public SkinLayout Layout => (Keys == 7 ? Layout7 : Layout4).Limited();
    public SkinSelection WithLayout(SkinLayout layout) => Keys == 7
        ? this with { Layout7 = layout.Limited() } : this with { Layout4 = layout.Limited() };
    public SkinSelection Choose(Guid id)
    {
        if (Selected == id) return this;
        var next = WithLayout(Layout with { Variant = 0 });
        return Keys == 7 ? next with { Seven = id } : next with { Four = id };
    }
}
public sealed record SkinPixels(int Width, int Height, byte[][] Strips);
public sealed record PreparedSkin(SkinMode Mode, Dictionary<int, SkinPixels> Images)
{
    public string[]? ImageNames { get; init; }
    public Guid PackageId { get; init; }
    public BmsArtwork? Bms { get; init; }
    public Func<Action<ActorClock, ActorOverride[]>>? CreateActorUpdate { get; init; }
}
public enum SkinNotice { None, RestoredDefault, MissingNotes, InterfaceOnly, MissingBodies }
public sealed record SkinView(SkinSelection Selection, SkinInfo[] Installed, PreparedSkin Skin, SkinNotice Notice,
    SkinImportReport? ImportReport = null);
public sealed record SkinImportReport(int Added, int Duplicates, string[] Errors);

public interface ISkinStore
{
    SkinSelection Restore();
    void Save(SkinSelection selection);
    SkinInfo[] List();
    (SkinInfo? Installed, (string Id, string Label)[] Choices) Install(string path, string? configuration, CancellationToken token);
    PreparedSkin Prepare(Guid id, int keys, CancellationToken token);
    IReadOnlyList<SkinInfo> BmsThemes { get; }
    PreparedSkin PrepareBms(Guid id, BmsLayout layout, BmsHoldMode holds, CancellationToken token);
    PreparedSkin? PrepareMenu(CancellationToken token);
    ISkinSounds OpenSounds(Guid id, CancellationToken token, bool menu = false);
    void Remove(Guid id);
}

// Commands are serialized by the caller. Only commit selection after a successful load.
public sealed class SkinSession(ISkinStore store, Func<string[]?, CancellationToken, SkinImportReport>? importLocal = null)
{
    private SkinSelection? current;
    private SkinSelection Current => current ??= store.Restore();

    public PreparedSkin? PrepareMenu(CancellationToken token) => store.PrepareMenu(token);

    public MenuSoundBank? MenuSounds()
    {
        var choice = Current;
        return choice.Selected == Guid.Empty || choice.Layout.Plain || choice.Layout.MuteHits
            ? null : new MenuSoundBank(store, choice.Selected);
    }

    public async Task<SkinSoundBank?> BindSoundsAsync(PreparedSkin skin, IPreparedAudioSamplePlayback output,
        CancellationToken token, string[]? chartPaths = null)
    {
        if (skin.PackageId == Guid.Empty || (Current with { Keys = skin.Mode.Keys }).Layout.MuteHits) return null;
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

    private Guid Selected(PlayChart chart) => chart.Bms != default
        ? Current.Bms.Selected(chart.Keys) ?? store.BmsThemes[0].Id
        : (Current with { Keys = chart.Keys }).Selected;

    private (PreparedSkin? Skin, float Cut, SkinLayout Layout) LoadRound(PlayChart chart, Guid id,
        SkinSelection choice, CancellationToken token)
    {
        var layout = chart.Keys is 4 or 7 ? (choice with { Keys = chart.Keys }).Layout : default;
        if (chart.Bms != default)
        {
            layout = layout with { Variant = 0 };
            if (store.BmsThemes.Any(theme => theme.Id == id))
                return (store.PrepareBms(id, chart.Bms, chart.HoldMode, token), choice.Cut, layout);
        }
        if (id == Guid.Empty) return (null, choice.Cut, layout);
        if (chart.Keys is not (4 or 7)) throw new InvalidDataException("皮肤与当前轨道布局不匹配。");
        return (store.Prepare(id, chart.Keys, token), choice.Cut, layout);
    }

    public (PreparedSkin? Skin, float Cut, SkinLayout Layout) PrepareRound(PlayChart chart, CancellationToken token)
    {
        try { return LoadRound(chart, Selected(chart), Current, token); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // A damaged optional skin must not prevent the song from starting.
            return LoadRound(chart, Guid.Empty, Current, token);
        }
    }

    public (SkinInfo[] Items, Guid Selected) RoundChoices(PlayChart chart)
    {
        var items = chart.Keys is 4 or 7 ? store.List().Where(item => item.Keys.Contains(chart.Keys)).ToArray() : [];
        if (chart.Bms != default) items = [.. store.BmsThemes, .. items];
        return (items, Selected(chart));
    }

    // Change only the active chart's key mode, keeping the menu's last browsed mode.
    // Unlike startup fallback, an invalid replacement must leave the old selection intact.
    public (PreparedSkin? Skin, float Cut, SkinLayout Layout) SelectRound(PlayChart chart, Guid id, CancellationToken token)
    {
        var next = chart.Bms != default
            ? Current with { Bms = Current.Bms.Choose(chart.Keys, id) }
            : (Current with { Keys = chart.Keys }).Choose(id);
        var prepared = LoadRound(chart, id, next, token);
        token.ThrowIfCancellationRequested();
        Save(next with { Keys = Current.Keys });
        return prepared;
    }

    public SkinView Open(CancellationToken token) => Load(Current, token, recover: true);
    public bool CanImportLocal => importLocal != null;
    public SkinView ImportLocal(CancellationToken token, string[]? paths = null)
    {
        if (importLocal == null) throw new NotSupportedException();
        var report = importLocal(paths, token);
        return Open(token) with { ImportReport = report };
    }
    public SkinView SwitchMode(int keys, CancellationToken token) =>
        Load(Current with { Keys = keys is 4 or 7 ? keys : throw new ArgumentOutOfRangeException(nameof(keys)) },
            token, recover: true);
    public SkinView Select(Guid id, CancellationToken token) => Load(Current.Choose(id), token);

    public (SkinView? View, (string Id, string Label)[] Choices) Import(string path, string? configuration, CancellationToken token)
    {
        var (info, choices) = store.Install(path, configuration, token);
        if (info == null) return (null, choices);
        var next = Current with { Keys = info.Keys.Contains(Current.Keys) ? Current.Keys : info.Keys[0] };
        try { return (Load(next.Choose(info.Id), token), []); }
        catch { store.Remove(info.Id); throw; }
    }

    public SkinView RemoveCurrent(CancellationToken token)
    {
        var id = Current.Selected;
        if (id == Guid.Empty) throw new InvalidOperationException("无法移除内置皮肤。");
        token.ThrowIfCancellationRequested();
        store.Remove(id);
        var cleared = Current.Choose(Guid.Empty) with { Bms = Current.Bms.Forget(id) };
        if (cleared.Four == id || cleared.Seven == id)
        {
            var other = cleared with { Keys = cleared.Keys == 4 ? 7 : 4 };
            cleared = other.Choose(Guid.Empty) with { Keys = cleared.Keys };
        }
        return Load(cleared, token);
    }

    public void SetDisplay(float cut, SkinLayout layout)
    {
        if (!float.IsFinite(cut)) throw new ArgumentOutOfRangeException(nameof(cut));
        Save(Current.WithLayout(layout) with { Cut = Math.Clamp(cut, 0, 2) });
    }

    private void Save(SkinSelection next)
    {
        if (current != next) store.Save(next);
        current = next;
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
                next = next.Choose(Guid.Empty);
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
        return new(next, installed, skin, notice);
    }
}
