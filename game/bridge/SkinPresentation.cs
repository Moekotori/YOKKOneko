using System.Linq;
using Godot.Collections;
using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

// Shared scene data for the installed library and the paused chart's compatible subset.
internal static class SkinPresentation
{
    public static Array Items(SkinInfo[] installed)
    {
        var items = new Array();
        foreach (var info in installed)
            items.Add(new Dictionary
            {
                ["id"] = info.Id.ToString(), ["name"] = info.Name, ["author"] = info.Author,
                ["format"] = info.Format, ["keys"] = info.Keys
            });
        return items;
    }

    public static Dictionary Display(SkinMode mode, SkinLayout layout) => new()
    {
        ["tilt"] = layout.Tilt, ["top"] = layout.Top, ["bottom"] = layout.Bottom, ["center"] = layout.Center,
        ["plain"] = layout.Plain, ["variant"] = layout.Variant, ["mute"] = layout.MuteHits,
        ["stage_cover"] = mode.Top != null || mode.Bottom != null ||
            mode.Stage?.TopCover != null || mode.Stage?.BottomCover != null
    };

    public static string[] Variants(SkinMode mode) => mode.Covers?.Select(c => c.Name).ToArray() ?? [];
}
