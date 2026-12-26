namespace YokkoNeko.Runtime.Skins;

// Imported 4K/7K packages can still be chosen on a compatible BMS chart.
// Other layouts share the built-in choices. Null follows the default theme.
public readonly record struct BmsSkinSelection(Guid? Four = null, Guid? Seven = null, Guid? Decks = null)
{
    public Guid? Selected(int lanes) => lanes switch { 4 => Four, 7 => Seven, _ => Decks };

    public BmsSkinSelection Choose(int lanes, Guid id) => lanes switch
    {
        4 => this with { Four = id },
        7 => this with { Seven = id },
        _ => this with { Decks = id }
    };

    public BmsSkinSelection Forget(Guid id) => this with
    {
        Four = Four == id ? null : Four, Seven = Seven == id ? null : Seven
    };
}
