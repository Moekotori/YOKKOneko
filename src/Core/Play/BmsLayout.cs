namespace YokkoNeko.Core.Play;

public enum BmsHoldMode { Normal, Charge, HellCharge }

// Source keys exclude turntables. Keep both DP decks the same width even when
// only one side contains scratch notes. The two turntables face outwards.
public readonly record struct BmsLayout(int Keys, bool HasScratch, bool Automatic = false)
{
    // A scratch-only chart must still have something for the player to perform.
    public static BmsLayout Resolve(int keys, bool scratch, bool autoScratch, int notes, int scratches) =>
        new(keys, scratch, autoScratch && scratch && notes > scratches);

    public bool Double => Keys is 10 or 14;
    public int Sides => Double ? 2 : 1;
    public int Width => Keys / Sides;
    public bool Manual => HasScratch && !Automatic;
    public int Lanes => Manual ? Keys + Sides : ChartMetadata.PlayableKeys(ChartFormat.Bms, Keys);
    public int FirstKey => Manual || Keys == 5 ? 1 : 0;
    public bool IsScratch(int lane) => Manual && (lane == 0 || Double && lane == Lanes - 1);
    public string Label => Manual ? $"{Keys}K+{Sides}S" : Automatic ? $"{Keys}K AUTO-SCR" : $"{Keys}K";

    public int Lane(int channel)
    {
        int column = channel % 10;
        bool right = channel >= 20;
        if (column == 6) return right ? Lanes - 1 : 0;
        return FirstKey + (right ? Width : 0) + (column <= 5 ? column - 1 : column - 3);
    }
}
