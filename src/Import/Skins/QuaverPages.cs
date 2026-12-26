using System.Globalization;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Keep dimensions in the V2 design space. Each view fits them to its own safe area.
internal static class QuaverPages
{
    public static MenuPages Read(Dictionary<string, string> source, Func<string, uint?> color)
    {
        float Value(string path, float standard, float min, float max) =>
            float.TryParse(source.GetValueOrDefault("Screens." + path), CultureInfo.InvariantCulture, out var n)
            && float.IsFinite(n) ? Math.Clamp(n, min, max) : standard;
        Dictionary<string, float> Page(string screen, params (string Key, float Standard, float Min, float Max)[] fields) =>
            fields.ToDictionary(f => f.Key, f => Value(screen + "." + f.Key, f.Standard, f.Min, f.Max));

        var main = Page("Main",
            ("Layout.HorizontalPadding", 160, 0, 1024), ("Layout.MinimumContentWidth", 640, 320, 1920),
            ("Layout.MinimumContentHeight", 620, 200, 1080), ("Layout.RowGap", 55, 0, 256),
            ("Logo.MinimumWidth", 320, 32, 1600), ("Logo.HorizontalMargin", 40, 0, 512),
            ("Logo.ViewportWidthRatio", .416667f, .05f, 1), ("Actions.Gap", 34, 0, 160),
            ("Actions.RowGap", 20, 0, 128), ("Actions.ButtonHeight", 64, 40, 200),
            ("Actions.SingleRowHeight", 76, 40, 256), ("Actions.WrappedRowHeight", 160, 80, 512),
            ("Actions.FourColumnBreakpoint", 1400, 320, 4096), ("Actions.TwoColumnMargin", 80, 0, 512),
            ("Actions.FontSize", 22, 12, 64), ("Actions.IndicatorWidth", 60, 0, 512),
            ("Actions.IndicatorHeight", 15, 0, 40), ("Actions.IndicatorSpacing", 4, 0, 32));
        var selection = Page("Selection",
            ("Layout.HorizontalPadding", 6, 0, 512), ("Layout.VerticalPadding", 6, 0, 256),
            ("Layout.FooterGap", 6, 0, 256), ("Layout.ContentGap", 20, 0, 256),
            ("Layout.LeftPanelWidth", 665, 1, 4096), ("Layout.RightPanelWidth", 1040, 1, 4096),
            ("Layout.FilterListGap", 10, 0, 128), ("Filter.Height", 60, 40, 180),
            ("Filter.SearchFontSize", 18, 12, 36), ("List.Gap", 10, 0, 128),
            ("List.SingleDifficultyRowHeight", 110, 40, 512), ("Mapset.Height", 80, 40, 512),
            ("Mapset.TitleFontSize", 20, 12, 48), ("Mapset.ArtistFontSize", 18, 10, 36),
            ("Mapset.CornerRadius", 6, 0, 64), ("Difficulty.Height", 80, 40, 512),
            ("Difficulty.CornerRadius", 6, 0, 64), ("LeftPanel.Padding", 10, 0, 128));
        selection["List.ShowBanners"] = source.GetValueOrDefault("Screens.Selection.List.ShowBanners")?.ToLowerInvariant()
            is "false" or "0" ? 0 : 1;
        var options = Page("Options", ("Layout.Width", 1268, 1100, 1800), ("Layout.Height", 622, 500, 900),
            ("Layout.WindowPadding", 16, 0, 256), ("Layout.Gap", 10, 0, 96), ("Layout.SidebarWidth", 318, 240, 450),
            ("Layout.ContentPadding", 10, 0, 96), ("Layout.CornerRadius", 6, 0, 20), ("Sidebar.ButtonSize", 40, 32, 80));
        var colors = new Dictionary<string, uint>();
        void Bind(string name, string path, uint fallback) => colors[name] = color("Screens." + path) ?? fallback;
        Bind("option_side", "Options.Sidebar.BackgroundColor", 0x273038ff);
        Bind("option_selected", "Options.Sidebar.SelectedColor", 0x6b83b2ff);
        Bind("option_text", "Options.Sidebar.TextColor", 0xd0dbedff);
        Bind("level_paper", "Selection.Difficulty.BackgroundColor", 0x162333ff);
        Bind("level_selected", "Selection.Difficulty.SelectedBackgroundColor", 0x44618cff);
        Bind("level_text", "Selection.Difficulty.TextColor", 0xffffffff);
        Bind("panel_fill", "Selection.LeftPanel.ContentColor", 0x273038ff);
        return new(main, selection, options, colors, (int)Value("Results.Title.FontSize", 24, 12, 80));
    }
}
