using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Runtime.Skins;

// The BMS tab previews the actual column count without changing the user's
// ordinary 4K/7K selection. An explicit bundled choice applies across modes.
internal sealed class BmsSkinBrowser(ISkinStore store)
{
    public Guid Id { get; private set; }
    public int Lanes { get; private set; }

    public SkinView Open(SkinSelection current, Guid? request, CancellationToken token)
    {
        var installed = store.List().Where(i => i.DeckKeys != 0).ToArray();
        int keys = current.Bms.LastMode is 4 or 5 or 7 or 9 or 10 or 14 ? current.Bms.LastMode : 7;
        var package = installed.FirstOrDefault(item => item.Id == request);
        if (package != null) keys = package.DeckKeys;
        var layout = new BmsLayout(keys, keys != 9);
        var chart = new SkinTarget(layout.Lanes, layout);
        var id = request ?? current.Bms.Selected(chart) ?? store.BmsThemes[0].Id;
        var notice = SkinNotice.None;
        var next = current.Bms;
        PreparedSkin skin;
        try
        {
            skin = id == Guid.Empty ? new PreparedSkin(SkinMode.Default(chart.Keys), []) :
                store.PrepareBms(id, layout, default, token);
        }
        catch (Exception e) when (request == null && id != store.BmsThemes[0].Id &&
                                   e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            next = next.Forget(id);
            id = store.BmsThemes[0].Id;
            skin = store.PrepareBms(id, layout, default, token);
            notice = SkinNotice.RestoredDefault;
        }
        if (request.HasValue)
            next = package != null ? next.SetMode(keys, id) :
                new BmsSkinSelection(id, id, id) { LastMode = keys };
        token.ThrowIfCancellationRequested();
        Id = id;
        Lanes = chart.Keys;
        return new SkinView(current with { Bms = next }, [.. store.BmsThemes, .. installed],
            skin with { DeckLayout = layout }, notice) { OnDeckPage = true };
    }

    public SkinSelection Remove(SkinSelection current, CancellationToken token)
    {
        if (Id == Guid.Empty || store.BmsThemes.Any(t => t.Id == Id))
            throw new InvalidOperationException("issue.skin.builtin");
        token.ThrowIfCancellationRequested();
        store.Remove(Id);
        return current with { Bms = current.Bms.Forget(Id) };
    }
}
