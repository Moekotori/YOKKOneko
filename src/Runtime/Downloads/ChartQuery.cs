using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

// A different catalog can deliver the same playable files. It must not change the
// library format, judgement, or identity of a work also listed in another mode.
public enum ChartListing { Default, OsuPacks, StepMania, Pms }

// A search is one conjunction. All per-chart conditions must match the same difficulty.
public sealed record ChartQuery(ChartFormat Format, string Text, int Keys = 0, double? Minimum = null,
    double? Maximum = null, string Problem = "")
{
    public ChartRange Tempo { get; init; }
    public ChartRange Length { get; init; }
    public ChartRange Notes { get; init; }
    public ChartRange LongNotePercent { get; init; }
    public ChartRange Songs { get; init; }
    public ChartTextRules Fields { get; init; } = ChartTextRules.Empty;
    public string SearchKeyword => Text.Length != 0 ? Text : Fields.Keyword;
    public string Status { get; init; } = "";
    public string Extension { get; init; } = "";
    public bool HideInstalled { get; init; }
    public bool OnlyInstalled { get; init; }
    public ChartListing Listing { get; init; }
    public string PackType { get; init; } = "";
    public bool OsuPacks => Listing == ChartListing.OsuPacks;
    public bool NineKeys => Format == ChartFormat.Bms && (Listing == ChartListing.Pms || Keys == 9 || Extension == "pms");
    public bool DifficultyFiltered => Keys != 0 || Minimum != null || Maximum != null || Tempo.Active ||
        Length.Active || Notes.Active || Extension.Length != 0 || LongNotePercent.Active || Fields.HasDifficulty;
    public bool Filtered => DifficultyFiltered || Status.Length != 0 || PackType.Length != 0 || HideInstalled ||
        OnlyInstalled || Fields.Count != 0 || Songs.Active;
    public string ListingStatus => Status.Length > 0 ? Status :
        Format == ChartFormat.Quaver || SearchKeyword.Length == 0 ? "ranked" : "all";
    public string RatingField => Format switch
    {
        ChartFormat.Quaver => "rating", ChartFormat.Etterna => "msd", ChartFormat.Bms => "level", _ => "stars"
    };

    public bool Matches(int keys, double rating, double bpm = 0, int seconds = 0, int notes = 0, string extension = "",
        string name = "", int? holds = null, string label = "") =>
        (NineKeys ? keys == 9 : Keys == 0 || keys == Keys) && new ChartRange(Minimum, Maximum).Matches(rating) &&
        Tempo.Matches(bpm) && Length.Matches(seconds) && Notes.Matches(notes) &&
        Fields.MatchesDifficulty(name, label) &&
        (!LongNotePercent.Active || holds is >= 0 && holds <= notes && notes > 0 &&
            LongNotePercent.Matches(Math.Round(100.0 * holds.Value / notes, 2, MidpointRounding.AwayFromZero), allowZero: true)) &&
        (Extension.Length == 0 || Extension.Equals(extension.TrimStart('.'), StringComparison.OrdinalIgnoreCase));

    public bool MatchesListing(ChartOffer item) => Songs.Matches(item.SongCount) && Fields.Matches(item);

    public bool MatchesInstall(bool installed) => installed ? !HideInstalled : !OnlyInstalled;

    internal static bool Compatible(int keys, string extension) => keys switch
    {
        0 => true,
        9 => extension is "" or "pms" or "bmson",
        _ => extension != "pms"
    };

    // On a button change keep the latest choice. Typed conflicts get a validation message instead.
    public ChartQuery SelectKeys(int keys) => this with
    {
        Keys = keys, Extension = Compatible(keys, Extension) ? Extension : ""
    };

    public ChartQuery SelectExtension(string extension) => this with
    {
        Extension = extension, Keys = Compatible(Keys, extension) ? Keys : 0
    };

    public static ChartQuery Parse(ChartFormat format, string text, ChartListing listing = ChartListing.Default) =>
        ChartQueryParser.Parse(format, text, listing);

    public string Compose()
    {
        var terms = new List<string>();
        if (Text.Length != 0) terms.Add(Text);
        if (Fields.Count != 0) terms.Add(Fields.Expression);
        if (Keys > 0) terms.Add($"key={Keys}");
        new ChartRange(Minimum, Maximum).Append(terms, RatingField, Format == ChartFormat.OsuMania);
        if (Status.Length != 0) terms.Add("status=" + Status);
        if (Extension.Length != 0) terms.Add("ext=" + Extension);
        if (PackType.Length != 0) terms.Add("type=" + PackType);
        Tempo.Append(terms, "bpm");
        Length.Append(terms, "length");
        Notes.Append(terms, "notes");
        LongNotePercent.Append(terms, "ln");
        Songs.Append(terms, "songs");
        if (HideInstalled) terms.Add("installed=no");
        if (OnlyInstalled) terms.Add("installed=yes");
        return string.Join(' ', terms);
    }
}
