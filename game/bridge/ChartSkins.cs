using System;
using System.Threading;
using Godot;
using YokkoNeko.Core.Skins;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

// Both entry points preview a draft. Only pause needs to update a live play field.
public abstract partial class ChartSkins : Node
{
    [Signal] public delegate void ListedEventHandler(Godot.Collections.Array items, int keys, string mode);
    [Signal] public delegate void PreviewedEventHandler(string selected, float cut,
        Godot.Collections.Dictionary display, string[] variants, string error);
    [Signal] public delegate void AppliedEventHandler(string error);

    protected SkinSession Skins { get; private set; } = null!;
    private SkinField preview = null!;
    private RoundSkinPreview? draft;
    private Guid active;
    private bool muted;

    public void BindPreview(SkinBridge source, SkinField sample) => (Skins, preview) = (source.Session, sample);
    protected abstract void Run(Action<SkinTarget, CancellationToken> work, Action<string> done);

    public void ListSkins() => Load(null);
    public void PreviewSkin(string id) => Load(id.Length == 0 ? Guid.Empty : Guid.Parse(id));
    public virtual void ReleasePreview() => draft = null;

    private void Load(Guid? requested)
    {
        SkinInfo[]? items = null;
        RoundSkinPreview? loaded = null;
        Run((target, token) =>
        {
            token.ThrowIfCancellationRequested();
            if (requested == null) items = Skins.RoundChoices(target).Items;
            loaded = Skins.PreviewRound(target, requested, token);
        }, error =>
        {
            if (error.Length != 0 || loaded == null)
            {
                EmitSignal(SignalName.Previewed, "", 0f, new Godot.Collections.Dictionary(), Array.Empty<string>(), error);
                return;
            }
            draft = loaded;
            if (items != null)
            {
                active = loaded.Id;
                muted = loaded.Layout.MuteHits;
                EmitSignal(SignalName.Listed, SkinPresentation.Items(items), loaded.Chart.Keys, loaded.Chart.Label);
            }
            var skin = loaded.Skin ?? new PreparedSkin(SkinMode.Default(loaded.Chart.Keys), new());
            preview.Apply(skin, loaded.Cut, loaded.Layout);
            var display = SkinPresentation.Display(skin.Mode, loaded.Layout);
            display["deck"] = loaded.Chart.Bms != default;
            EmitSignal(SignalName.Previewed, loaded.Id == Guid.Empty ? "" : loaded.Id.ToString(), loaded.Cut,
                display, SkinPresentation.Variants(skin.Mode), "");
        });
    }

    public void ApplySkin(float cut, int top, int bottom, bool center, bool plain, int variant, bool muteHits, int tilt = 0)
    {
        var next = draft ?? throw new InvalidOperationException("issue.skin.preview");
        var layout = new SkinLayout(top, bottom, center, plain, variant, muteHits, tilt).Limited();
        Apply(next, cut, layout, active != next.Id || muted != muteHits);
    }

    protected virtual void Apply(RoundSkinPreview next, float cut, SkinLayout layout, bool changeSounds) =>
        Run((_, token) => Skins.ApplyRound(next, cut, layout, token), AppliedResult);

    protected void AppliedResult(string error) => EmitSignal(SignalName.Applied, error);
}
