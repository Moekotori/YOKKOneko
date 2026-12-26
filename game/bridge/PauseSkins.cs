using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

public partial class PauseSkins : Node
{
    [Signal] public delegate void ListedEventHandler(Godot.Collections.Array choices, string selected, string error);
    [Signal] public delegate void AppliedEventHandler(string error);
    private PlayBridge round = null!;
    private SkinBridge library = null!;
    private PlayField field = null!;

    public void Bind(PlayBridge play, SkinBridge source, PlayField target) =>
        (round, library, field) = (play, source, target);

    public void ListSkins()
    {
        var skins = library.Session;
        (SkinInfo[] Items, Guid Selected) choices = ([], Guid.Empty);
        round.DuringPause((session, _, token) =>
        {
            token.ThrowIfCancellationRequested();
            choices = skins.RoundChoices(session.Chart);
            return Task.CompletedTask;
        }, error =>
        {
            var items = new Godot.Collections.Array();
            foreach (var entry in choices.Items)
                items.Add(new Godot.Collections.Dictionary
                {
                    ["id"] = entry.Id.ToString(), ["name"] = entry.Name,
                    ["author"] = entry.Author, ["format"] = entry.Format
                });
            var selected = choices.Items.Any(item => item.Id == choices.Selected) ? choices.Selected.ToString() : "";
            EmitSignal(SignalName.Listed, items, selected, error);
        });
    }

    public void SelectSkin(string id)
    {
        var skins = library.Session;
        (PreparedSkin? Skin, float Cut, SkinLayout Layout) next = default;
        YokkoNeko.Core.Storyboards.Storyboard? board = null;
        round.DuringPause(async (session, files, token) =>
        {
            var key = id.Length == 0 ? Guid.Empty : Guid.Parse(id);
            next = skins.SelectRound(session.Chart, key, token);
            board = session.Chart.Storyboard;
            await session.PrepareSoundsAsync(skins, next.Skin, token, files.SamplePaths,
                files.MusicRendered).ConfigureAwait(false);
        }, error =>
        {
            if (error.Length == 0)
            {
                field.PrepareSkin(next.Skin, next.Cut, next.Layout);
                round.Storyboard?.BindSkin(board, field.Textures, next.Skin?.ImageNames);
                library.RefreshMenu();
            }
            EmitSignal(SignalName.Applied, error);
        });
    }
}
