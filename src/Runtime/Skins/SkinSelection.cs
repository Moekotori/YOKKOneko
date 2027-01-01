namespace YokkoNeko.Runtime.Skins;

public sealed record SkinSelection(Guid Four = default, Guid Seven = default, int Keys = 4, float Cut = 0,
    SkinLayout Layout4 = default, SkinLayout Layout7 = default)
{
    public BmsSkinSelection Bms { get; init; }
    public SkinLayout OtherLayout { get; init; }
    // Preserve distinct installed 7K choices in files predating the follow flag.
    public bool ManualSeven { get; init; } = Seven != Guid.Empty && Seven != Four;
    // Old files shared trim across modes and covers between 7K and seven-column BMS.
    public float? Cut7 { get; init; }
    public SkinLayout? DeckLayout7 { get; init; }

    public Guid Selected => Keys == 7 ? Seven : Four;
    public SkinLayout Layout => Display(Keys, false);
    public float Trim(int keys, bool deck) =>
        !deck && keys == 7 && Cut7 is >= 0 and <= 2 ? Cut7.Value : Cut;

    public SkinLayout Display(int keys, bool deck)
    {
        var layout = keys switch
        {
            4 => Layout4,
            7 => deck ? DeckLayout7 ?? Layout7 : Layout7,
            _ => OtherLayout
        };
        return (deck ? layout with { Variant = Bms.Variant(keys) } : layout).Limited();
    }

    public SkinSelection WithDisplay(float cut, SkinLayout layout, bool deck)
    {
        cut = Math.Clamp(cut, 0, 2);
        var next = this;
        if (cut != Trim(Keys, deck))
            next = !deck && Keys == 7 ? this with { Cut7 = cut } : this with { Cut7 = Trim(7, false), Cut = cut };
        if (deck) layout = layout with { Variant = Layout.Variant };
        return next.WithLayout(layout.Limited(), deck);
    }

    private SkinSelection WithLayout(SkinLayout layout, bool deck) => Keys switch
    {
        4 => this with { Layout4 = layout },
        7 when deck => this with { DeckLayout7 = layout },
        7 when layout != Layout7 => this with { DeckLayout7 = DeckLayout7 ?? Layout7, Layout7 = layout },
        7 => this,
        _ => this with { OtherLayout = layout }
    };

    public SkinSelection Choose(Guid id, bool local = true)
    {
        var next = Selected == id ? this : WithLayout(Layout with { Variant = 0 }, false);
        return Keys == 7 ? next with { Seven = id, ManualSeven = local } : next with { Four = id };
    }
}
