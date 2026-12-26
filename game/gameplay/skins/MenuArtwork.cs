using System;
using System.Linq;
using Godot;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Gameplay;

// Materialize declarative backgrounds on the main thread only when changing skins.
internal static class MenuArtwork
{
    public static Texture2D? Background(SkinTextures textures, MenuBackdrop? bg)
    {
        if (bg == null) return null;
        if (bg.Image != null) return textures.Single(bg.Image);
        if (bg.Stops.Length == 0) return null;
        var stops = bg.Stops.Length == 1 ? new[] { bg.Stops[0], bg.Stops[0] with { Position = 1 } } : bg.Stops;
        var gradient = new Gradient { Offsets = stops.Select(s => s.Position).ToArray(),
            Colors = stops.Select(s => new Color(s.Color)).ToArray() };
        Vector2 dir = Vector2.Right.Rotated(Mathf.DegToRad(bg.Angle));
        Vector2 extent = dir * (Math.Abs(dir.X) + Math.Abs(dir.Y)) * .5f;
        var origin = new Vector2(bg.X, bg.Y);
        return new GradientTexture2D
        {
            Gradient = gradient, Width = 512, Height = 288,
            Fill = bg.Radial ? GradientTexture2D.FillEnum.Radial : GradientTexture2D.FillEnum.Linear,
            FillFrom = bg.Radial ? origin : Vector2.One / 2 - extent,
            FillTo = bg.Radial ? origin + Vector2.Right * bg.Radius : Vector2.One / 2 + extent
        };
    }

    public static void Apply(Godot.Collections.Dictionary art, SkinTextures textures, MenuTheme theme)
    {
        void Ink(string key, uint? value)
        {
            if (value is uint rgba) art[key] = new Color(rgba);
        }
        if (Background(textures, theme.Home) is { } home)
        {
            art["home"] = home;
            art["home_fit"] = theme.Home!.Fit;
        }
        if (Background(textures, theme.Selection) is { } select) art["selection"] = select;
        if (textures.Single(theme.Logo) is { } logo) art["logo"] = logo;
        if (theme.MapBrightness is float brightness) art["map_brightness"] = brightness;
        art["logo_scale"] = theme.LogoScale;
        art["corner"] = theme.CornerRadius;
        Ink("accent", theme.Accent);
        Ink("action_text", theme.Text);
        Ink("action", theme.Button);
        Ink("action_hover", theme.Hover);
        Ink("row_color", theme.Row);
        Ink("selected_color", theme.SelectedRow);
        Ink("artist_color", theme.Artist);
        Ink("border_color", theme.Border);
        if (theme.Pages is { } pages)
        {
            static Godot.Collections.Dictionary Layout(System.Collections.Generic.Dictionary<string, float> source)
            {
                var layout = new Godot.Collections.Dictionary();
                foreach (var (key, value) in source) layout[key] = value;
                return layout;
            }
            art["main_layout"] = Layout(pages.Main);
            art["selection_layout"] = Layout(pages.Selection);
            art["options_layout"] = Layout(pages.Options);
            foreach (var (key, color) in pages.Colors) Ink(key, color);
        }
        if (theme.Player is { } player)
        {
            if (textures.Single(player.Previous) is { } previous) art["player_previous"] = previous;
            if (textures.Single(player.Next) is { } next) art["player_next"] = next;
            if (textures.Single(player.Play) is { } play) art["player_play"] = play;
            if (textures.Single(player.Pause) is { } pause) art["player_pause"] = pause;
            Ink("player_title", player.Title);
            Ink("player_artist", player.Artist);
            Ink("player_ink", player.Foreground);
        }
    }
}
