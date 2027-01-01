using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class ManiaInterface(ManiaArt art, IniSection general, IniSection fonts)
{
    private DigitFont? Font(string type)
    {
        string prefix = fonts.Value(type + "Prefix", "score").Trim('"').TrimEnd('-');
        string score = fonts.Value("ScorePrefix", "score").Trim('"').TrimEnd('-');
        var glyphs = new Sprite?[DigitFont.Characters.Length];
        for (int i = 0; i < glyphs.Length; i++)
        {
            string suffix = i switch { 10 => "dot", 11 => "percent", 12 => "x", _ => i.ToString() };
            glyphs[i] = art.Get($"{prefix}-{suffix}") ?? art.Get($"{score}-{suffix}")
                ?? art.Get($"score-{suffix}");
        }
        if (glyphs.Take(10).Any(g => g == null)) return null;
        return new(glyphs, fonts.Number(type + "Overlap", 0, -128, 128));
    }

    public SkinHud Read(IniSection s, bool modern, bool reverse)
    {
        var burst = art.Get("comboburst-mania") ?? art.Get("comboburst");
        int side = s.Value("ComboBurstStyle").ToLowerInvariant() switch
        {
            "0" or "left" => 0, "2" or "both" => 2, _ => 1
        };
        return new(Font("Score"), Font("Combo"), s.Number("ComboPosition", 111, -480, 960),
            art.Get("scorebar-bg"), art.Get("scorebar-colour"),
            art.Named(s, "WarningArrow", "mania-warningarrow", reverse),
            modern || general.Number("Version", 1) >= 2.4 ? 1 : 1.6f,
            art.Get("scorebar-marker") ?? art.Get("scorebar-ki"),
            art.Get("scorebar-kidanger"), art.Get("scorebar-kidanger2"), burst, side)
        {
            ManiaCombo = new(s.Color("ColourHold", 0xffbf33ff), s.Color("ColourBreak", 0xff0000ff),
                general.Flag("ComboBurstRandom"))
        };
    }
}
