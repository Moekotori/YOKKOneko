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
public sealed record ManiaComboStyle(uint Hold, uint Break, bool RandomBursts);

public sealed record SkinHud(DigitFont? Score, DigitFont? Combo, float ComboPosition, Sprite? ScoreBar,
    Sprite? BarFill, Sprite? Warning, float OverlayScale = 1, Sprite? Marker = null,
    Sprite? Danger = null, Sprite? Critical = null, Sprite? Burst = null, int BurstSide = 0)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SkinGauge? Gauge { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SkinCounterLayout? Counters { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ManiaComboStyle? ManiaCombo { get; init; }
    public IEnumerable<Sprite?> Sprites() => (Score?.Glyphs ?? []).Concat(Combo?.Glyphs ?? [])
        .Concat([ScoreBar, BarFill, Warning, Marker, Danger, Critical, Burst, Gauge?.Back, Gauge?.Fill]);
}
