using System;
using System.Collections.Generic;
using Godot;
using Settings = Godot.Collections.Dictionary;

namespace YokkoNeko.Gameplay;

// Sync only on layout edits, retaining nodes across drags and resizes. Copies
// are field children, never children of an original which may itself be hidden.
internal sealed class HudCopies(PlayField field, Dictionary<string, HudWidget> items)
{
    private readonly Dictionary<string, HudWidget> sources = new();

    public void Sync(Settings layout)
    {
        foreach (var (id, parent) in sources)
        {
            if (layout.ContainsKey(id)) continue;
            var item = items[id];
            parent.Placements.Remove(item);
            items.Remove(id);
            sources.Remove(id);
            item.ReleasePlate();
            item.Node.Free();
        }
        foreach (var key in layout.Keys)
        {
            var id = key.AsString();
            int split = id.IndexOf('_');
            if (split < 1 || items.ContainsKey(id) ||
                !items.TryGetValue(id[..split], out var parent) ||
                !int.TryParse(id.AsSpan(split + 1), out int n) || n < 2) continue;
            var control = Copy(parent, id);
            field.AddChild(control);
            // Before entering the tree a ProgressBar inherits Godot's fallback
            // minimum height (25 px) instead of the theme's thin gauge.
            if (control is ProgressBar)
            {
                control.OffsetRight = parent.Node.OffsetRight;
                control.OffsetBottom = parent.Node.OffsetBottom;
            }
            var item = new HudWidget(control, true, parent.Kind);
            items.Add(id, item);
            sources.Add(id, parent);
            parent.Placements.Add(item);
            field.PrepareCopy(control);
        }
    }

    public void MatchSkin()
    {
        // Deck skins can scale or recolour the native counters before placement.
        foreach (var (id, source) in sources)
        {
            var copy = items[id].Node;
            copy.Scale = source.Node.Scale;
            if (source.Node is Label label && source.Kind == "Accuracy")
                ((Label)copy).AddThemeColorOverride("font_color", label.GetThemeColor("font_color"));
        }
    }

    // The template is restored first. Recreate runtime-only children in _Ready,
    // and give each gauge its own mutable fill resource.
    private static Control Copy(HudWidget parent, string id)
    {
        var node = parent.Node;
        var clone = (Control)node.Duplicate((int)Godot.Node.DuplicateFlags.Scripts);
        if (clone is ScoreDifference)
            foreach (var child in clone.GetChildren()) child.Free();
        clone.Name = id;
        clone.Scale = Vector2.One;
        clone.Modulate = Colors.White;
        clone.Position = node.GetParentControl().Size * parent.OriginalAnchor + parent.OriginalOffset;
        if (node.AnchorRight == parent.OriginalAnchor.X) clone.Size = parent.Design;
        if (clone is Label label)
        {
            label.ThemeTypeVariation = parent.Typeface;
            label.HorizontalAlignment = parent.Alignment;
            label.AddThemeColorOverride("font_color", parent.OriginalColor);
        }
        if (clone is ProgressBar gauge)
        {
            var fill = (StyleBoxFlat)gauge.GetThemeStylebox("fill").Duplicate();
            fill.BgColor = parent.OriginalColor;
            gauge.AddThemeStyleboxOverride("fill", fill);
        }
        return clone;
    }
}
