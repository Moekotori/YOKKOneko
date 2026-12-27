namespace YokkoNeko.Runtime.Skins;

// An imported play skin belongs to a key mode, with and without its scratch.
// A 5K chart can occupy seven physical columns, so index those overrides by
// chart key count. Existing per-column preferences remain valid.
public readonly record struct BmsSkinSelection(Guid? Four = null, Guid? Seven = null, Guid? Decks = null)
{
    // BMS can use a different package even when its lane count matches a normal chart.
    public int FourVariant { get; init; }
    public int SevenVariant { get; init; }
    public int DeckVariant { get; init; }
    public Dictionary<int, Guid>? Imported { get; init; }
    public int LastMode { get; init; }

    public Guid? Selected(SkinTarget target) => Imported?.TryGetValue(target.Bms.Keys, out var id) == true
        ? id : Selected(target.Keys);

    public BmsSkinSelection SetMode(int keys, Guid? imported)
    {
        var next = Imported == null ? new Dictionary<int, Guid>() : new(Imported);
        if (imported is { } id) next[keys] = id;
        else next.Remove(keys);
        return this with { Imported = next.Count == 0 ? null : next, LastMode = keys };
    }

    public Guid? Selected(int lanes) => lanes switch { 4 => Four, 7 => Seven, _ => Decks };
    public int Variant(int lanes) => lanes switch { 4 => FourVariant, 7 => SevenVariant, _ => DeckVariant };

    public BmsSkinSelection Choose(int lanes, Guid id, int variant = 0) => lanes switch
    {
        4 => this with { Four = id, FourVariant = variant },
        7 => this with { Seven = id, SevenVariant = variant },
        _ => this with { Decks = id, DeckVariant = variant }
    };

    public BmsSkinSelection Forget(Guid id) => this with
    {
        Four = Four == id ? null : Four, Seven = Seven == id ? null : Seven, Decks = Decks == id ? null : Decks,
        Imported = Imported?.Where(pair => pair.Value != id).ToDictionary(),
        DeckVariant = Decks == id ? 0 : DeckVariant,
        FourVariant = Four == id ? 0 : FourVariant, SevenVariant = Seven == id ? 0 : SevenVariant
    };
}
