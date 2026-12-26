namespace YokkoNeko.Core.Skins;

public sealed record MenuStop(float Position, uint Color);
public sealed record MenuPlayer(Sprite? Previous, Sprite? Play, Sprite? Pause, Sprite? Next,
    uint? Title, uint? Artist, uint? Foreground);
public sealed record MenuBackdrop(Sprite? Image, string Fit, MenuStop[] Stops,
    float Angle, bool Radial, float X, float Y, float Radius);

public sealed record MenuTheme(MenuBackdrop? Home, MenuBackdrop? Selection, MenuBackdrop? Results,
    Sprite? Logo, float LogoScale, uint? Accent, uint? Text, uint? Button, uint? Hover,
    float CornerRadius, uint? Row, uint? SelectedRow, uint? RowText, uint? Artist, uint? Border,
    uint? ResultText, float? MapBrightness, MenuPlayer Player)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MenuPages? Pages { get; init; }
}

public sealed record MenuPages(Dictionary<string, float> Main, Dictionary<string, float> Selection,
    Dictionary<string, float> Options, Dictionary<string, uint> Colors, int ResultTitleSize);
