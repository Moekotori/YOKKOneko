using System.Text.Json.Serialization;

namespace YokkoNeko.Core.Skins;

public sealed record LaneCover(string Name, Sprite?[] Idle, Sprite?[] Pressed);

public sealed record DigitFont(Sprite?[] Glyphs, float Overlap)
{
    public const string Characters = "0123456789.%x";
}

public sealed record SkinGauge(Sprite? Back, Sprite? Fill, bool Vertical, bool Left, bool Top,
    float Scale, float X, float Y);

public sealed record SkinCounterLayout(float ComboX, float ScoreScale, float AccuracyScale, float RatingHeight);

public sealed record SkinHud(DigitFont? Score, DigitFont? Combo, float ComboPosition, Sprite? ScoreBar,
    Sprite? BarFill, Sprite? Warning, float OverlayScale = 1, Sprite? Marker = null,
    Sprite? Danger = null, Sprite? Critical = null, Sprite? Burst = null, int BurstSide = 0)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SkinGauge? Gauge { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SkinCounterLayout? Counters { get; init; }
    public IEnumerable<Sprite?> Sprites() => (Score?.Glyphs ?? []).Concat(Combo?.Glyphs ?? [])
        .Concat([ScoreBar, BarFill, Warning, Marker, Danger, Critical, Burst, Gauge?.Back, Gauge?.Fill]);
}

public sealed record SkinMenus(Sprite? Background, Sprite? SongButton, Sprite? Back, Sprite? Pause,
    Sprite? Resume, Sprite? Retry, Sprite? Quit, Sprite? Results, Sprite? ResultsTitle, Sprite? ResultsRetry,
    uint? ActiveText, uint? InactiveText, Sprite? Fail = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MenuTheme? Theme { get; init; }
    public IEnumerable<Sprite?> Selection() => [Background, SongButton, Back, Theme?.Logo, Theme?.Home?.Image, Theme?.Selection?.Image,
        Theme?.Player?.Previous, Theme?.Player?.Play, Theme?.Player?.Pause, Theme?.Player?.Next];
    public IEnumerable<Sprite?> Round() => [Pause, Resume, Retry, Quit, Results, ResultsTitle, ResultsRetry, Back, Fail, Theme?.Results?.Image];
}
