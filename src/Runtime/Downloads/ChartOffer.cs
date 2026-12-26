using System.Globalization;
using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

public sealed record ChartSource(string Name, Uri Address);
public sealed record PackTrack(string Title, string Artist, int SetId = 0, Uri? Thumbnail = null);

// Filtered BMS hits carry a work ID. Resolve the author's URL on demand. Never download Page as an archive.
public sealed record ChartOffer(ChartFormat Format, string Title, string Artist, string Credit, string Detail,
    ChartSource[] Sources, Uri? Page, int SetId = 0, int BeatmapId = 0)
{
    public Uri? File => Sources.FirstOrDefault()?.Address;
    public bool HasOsuMirrors => Format == ChartFormat.OsuMania && SetId > 0;
    // Null for an individual set. An empty tag denotes a direct osu! pack ZIP.
    public string? PackTag { get; init; }
    public bool IsOsuPack => Format == ChartFormat.OsuMania && PackTag != null;
    public PackTrack[] Tracks { get; init; } = [];
    public int SongCount { get; init; }
    public bool Oversized { get; init; }
    public Uri? Thumbnail { get; init; }
    // Pattern searches omit BMS previews but share the work URL with the unfiltered listing.
    public Uri? ThumbnailKey => Format == ChartFormat.Bms ? Page : Thumbnail;
    public bool Installed { get; init; }
    public string? PendingBmsId { get; init; }
    public bool CanDownload => File != null || PendingBmsId != null;
    public ChartDifficulty[] Difficulties { get; init; } = [];
    public bool Filtered { get; init; }
    public ChartOffer SelectDifficulty(int index) => index == -1 ? this :
        (uint)index < Difficulties.Length ? this with { Difficulties = [Difficulties[index]], Filtered = true } :
        throw new DownloadException("query");
    public string KeyLabel => string.Join(" / ", Difficulties.Select(d => d.Keys).Distinct().Order().Select(k => $"{k}K"));
    public string RatingLabel
    {
        get
        {
            var ratings = Difficulties.Where(d => d.Rating > 0).Select(d => d.Rating).ToArray();
            if (ratings.Length == 0) return "";
            bool bms = Format == ChartFormat.Bms;
            string Number(double n) => n.ToString(bms ? "0.##" : "0.00", CultureInfo.InvariantCulture);
            double low = ratings.Min(), high = ratings.Max();
            string prefix = Format switch { ChartFormat.Bms => "Lv. ", ChartFormat.Quaver => "DR ", _ => "★ " };
            return prefix + Number(low) + (low == high ? "" : "–" + Number(high));
        }
    }
    public string Summary => Difficulties.Length == 0 ? Detail : (KeyLabel + "   " + RatingLabel).TrimEnd();
}

public readonly record struct ChartDifficulty(int Keys, double Rating, int Id, string Name,
    double Bpm = 0, int Seconds = 0, bool VariableBpm = false, int Notes = 0, string Caption = "", int? Holds = null);
