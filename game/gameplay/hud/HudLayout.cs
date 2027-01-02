using System.Collections.Generic;
using Godot;
using Settings = Godot.Collections.Dictionary;

namespace YokkoNeko.Gameplay;

// Keep scene defaults and the typed set of editable widgets together. Layout data
// crosses the script boundary only on edits or when entering a round.
internal sealed class HudLayout
{
    private readonly Dictionary<string, HudWidget> items = new();
    private readonly Dictionary<string, HudWidget> templates = new();
    private readonly HudCopies copies;
    private readonly PlayField field;
    private readonly List<HudWidget> decorated = new();
    public HudWidget Score { get; }
    public HudWidget Accuracy { get; }
    public HudWidget Combo { get; }
    public HudWidget Rating { get; }
    public HudWidget Difference { get; }
    public HudWidget Ceiling { get; }
    public HudWidget Progress { get; }
    public SongProgress ProgressClock { get; } = new();
    public HudWidget Health { get; }
    public HudWidget Clock { get; }
    public HudWidget Track { get; }
    public HudWidget Grades { get; }
    public HudWidget Keys { get; }
    public HudWidget HitError { get; }
    public HudWidget Flow { get; }
    public HudWidget Text { get; }
    public HudWidget Image { get; }
    public HudWidget[] Training { get; }
    internal Dictionary<string, HudWidget>.ValueCollection Items => items.Values;
    public HudWidget this[string name] => items[name];

    public HudLayout(PlayField field)
    {
        this.field = field;
        copies = new(field, items);
        HudWidget Register(string name)
        {
            var control = field.GetNode<Control>(name);
            var widget = new HudWidget(control, control.Visible || control == field.Difference, name);
            widget.Placements.Add(widget);
            widget.RefreshGroup();
            return templates[name] = items[name] = widget;
        }
        Score = Register("Score");
        Accuracy = Register("Accuracy");
        Combo = Register("Combo");
        Rating = Register("Rating");
        Difference = Register("Difference");
        Ceiling = Register("Ceiling");
        Progress = Register("Progress");
        Health = Register("Health");
        Clock = Register("Clock");
        Track = Register("Track");
        Grades = Register("Grades");
        Register("Bpm");
        Register("Rate");
        Register("MaxCombo");
        Register("Misses");
        Register("Remaining");
        Register("Percent");
        Keys = Register("Keys");
        HitError = Register("HitError");
        Register("PP");
        Register("UR");
        Register("CPS");
        Flow = Register("Flow");
        Text = Register("Text");
        Image = Register("Image");
        Training = [Register("DanMeter"), Register("Target"), Register("Curve"), Register("Load"), Register("Bias"), Register("Run")];
    }

    public void Read(Settings layout, Vector2 area)
    {
        Restore(area);
        copies.Sync(layout);
        decorated.Clear();
        foreach (var (key, item) in items)
        {
            var settings = layout.TryGetValue(key, out var value) ? value.AsGodotDictionary() : null;
            item.Read(settings);
            if (item.Enabled && item.Style.Length != 0) decorated.Add(item);
            if (item.Node is HudText text) text.Configure(settings);
            if (item.Node is HudImage picture) picture.Bind(settings, field is HudSample);
        }
        foreach (var template in templates.Values) template.RefreshGroup();
    }

    public void DrawStyles(bool health, bool combo, bool rating)
    {
        foreach (var item in decorated)
        {
            if (!item.Artwork && !item.Node.Visible) continue;
            if (item.Kind == "Health" && !health || item.Kind == "Combo" && !combo || item.Kind == "Rating" && !rating)
                continue;
            item.Plate?.Draw(field, item.Bounds);
        }
    }

    public void BindKeys(string[] labels)
    {
        foreach (var item in Keys.Placements) ((KeyStrip)item.Node).Bind(labels);
    }

    public void ShowKeys(int mask)
    {
        foreach (var item in Keys.Placements)
            if (item.Enabled) ((KeyStrip)item.Node).Present(mask);
    }

    public void ReleasePictures()
    {
        foreach (var item in Image.Placements) ((HudImage)item.Node).Texture = null;
    }

    public void ReleasePlates()
    {
        foreach (var item in items.Values) item.ReleasePlate();
    }

    public void Restore(Vector2 area)
    {
        if (Accuracy.Node.Size != Accuracy.Design) Accuracy.Node.Size = Accuracy.Design;
        foreach (var item in items.Values) item.Restore(area);
    }

    private float feedbackSpacing;

    public void PlaceFeedback(Vector2 combo, Vector2 rating, bool stack)
    {
        feedbackSpacing = 0;
        if (stack)
        {
            // Centre the pair on the skin's anchor. Reserve room for the
            // combo pulse, the judgement rise and the outgoing broken combo.
            float comboHeight = Combo.Node.Size.Y * (Combo.Anchored ? Combo.Scale : 1);
            float ratingHeight = Rating.Node.Size.Y * (Rating.Anchored ? Rating.Scale : 1);
            feedbackSpacing = comboHeight * .60f + ratingHeight * .57f + 6;
            combo.Y -= feedbackSpacing * .5f;
            rating.Y += feedbackSpacing * .5f;
        }
        Combo.Node.Position = combo - Combo.Node.Size * .5f;
        Rating.Node.Position = rating - Rating.Node.Size * .5f;
    }

    public void Arrange(Vector2 area, PlayArea stage, bool deck, bool mania)
    {
        Keys.FitWidth(stage.Bounds.Position.X, 246);
        Track.FitWidth(stage.Bounds.Position.X, 200);
        copies.MatchSkin();
        // A skin can supply score digits but lack a usable decimal or percent.
        // Stack either kind of accuracy under the score's natural bounds. Moving
        // the score alone must not drag a separately editable counter with it.
        Vector2? accuracy = null;
        if (!deck && Accuracy.Anchored && !(field.CounterPanels != null && Accuracy.Artwork && Score.Artwork))
        {
            if (!Accuracy.Artwork && Accuracy.Style.Length == 0)
                SongProgress.FitLabel((Label)Accuracy.Node);
            var half = Accuracy.Reference.Size * (Accuracy.Scale * .5f);
            float gap = mania && Accuracy.Artwork ? 11 : 7;
            accuracy = Score.Reference.End + new Vector2(-half.X, half.Y + gap);
        }
        Vector2? Anchor(HudWidget item) => stage.Moved && item.Anchored && !(deck && item.Artwork)
            ? stage.Anchor(item.Reference.GetCenter()) : null;
        var combo = Anchor(Combo);
        var judgement = Anchor(Rating);
        if (combo is { } top && judgement is { } bottom)
        {
            var a = Combo.Reference;
            var b = Rating.Reference;
            if (feedbackSpacing > 0)
            {
                // A shortened stage moves the anchors but does not shrink text.
                // Keep the pair together even when the stage touches a screen edge.
                float min = a.Size.Y * Combo.Scale * .5f;
                float max = area.Y - b.Size.Y * Rating.Scale * .5f - feedbackSpacing;
                float y = Mathf.Clamp(top.Y, min, Mathf.Max(min, max));
                combo = new Vector2(top.X, y);
                judgement = new Vector2(bottom.X, y + feedbackSpacing);
            }
            else
            {
                // Preserve the skin's original gap and reversed judgement order.
                float gap = b.GetCenter().Y - a.GetCenter().Y;
                float space = Mathf.Min(Mathf.Abs(gap), (a.Size.Y + b.Size.Y) * .5f);
                if (Mathf.Abs(bottom.Y - top.Y) < space)
                    judgement = new Vector2(bottom.X, top.Y + Mathf.Sign(gap) * space);
            }
        }
        Score.Arrange(area, null);
        Accuracy.Arrange(area, accuracy);
        ProgressClock.Arrange(field, this, mania);
        // The timing rail uses the final bounds of the other widgets.
        foreach (var item in items.Values)
            if (item != HitError && item != Score && item != Accuracy)
                item.Arrange(area, item == Combo ? combo : item == Rating ? judgement : null);
    }
}
