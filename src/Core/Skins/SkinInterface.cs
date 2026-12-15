namespace YokkoNeko.Core.Skins;

public sealed record LaneCover(string Name, Sprite?[] Idle, Sprite?[] Pressed);

public sealed record DigitFont(Sprite?[] Glyphs, float Overlap)
{
    public const string Characters = "0123456789.%x";
}

public sealed record SkinHud(DigitFont? Score, DigitFont? Combo, float ComboPosition, Sprite? ScoreBar,
    Sprite? BarFill, Sprite? Warning, float OverlayScale = 1, Sprite? Marker = null,
    Sprite? Danger = null, Sprite? Critical = null, Sprite? Burst = null, int BurstSide = 0)
{
    public IEnumerable<Sprite?> Sprites() => (Score?.Glyphs ?? []).Concat(Combo?.Glyphs ?? [])
        .Concat([ScoreBar, BarFill, Warning, Marker, Danger, Critical, Burst]);
}

public sealed record SkinMenus(Sprite? Background, Sprite? SongButton, Sprite? Back, Sprite? Pause,
    Sprite? Resume, Sprite? Retry, Sprite? Quit, Sprite? Results, Sprite? ResultsTitle, Sprite? ResultsRetry,
    uint? ActiveText, uint? InactiveText, Sprite? Fail = null)
{
    public IEnumerable<Sprite?> Selection() => [Background, SongButton, Back];
    public IEnumerable<Sprite?> Round() => [Pause, Resume, Retry, Quit, Results, ResultsTitle, ResultsRetry, Back, Fail];
}
