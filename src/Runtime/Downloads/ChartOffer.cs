using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
    public ChartListing Listing { get; init; }
    public string Game => IsOsuPack ? nameof(ChartListing.OsuPacks) :
        Listing == ChartListing.Default ? Format.ToString() : Listing.ToString();
    // Null for an individual set. An empty tag denotes a direct osu! pack ZIP.
    public string? PackTag { get; init; }
    public bool IsOsuPack => Format == ChartFormat.OsuMania && PackTag != null;
    public PackTrack[] Tracks { get; init; } = [];
    public int SongCount { get; init; }
    public string PackType { get; init; } = "";
    public bool Oversized { get; init; }
    public bool ViaBrowser { get; init; }
    public Uri? BrowserPage { get; init; }
    public string PackageMd5 { get; init; } = "";
    public Uri? Thumbnail { get; init; }
    // Pattern searches omit BMS previews but share the work URL with the unfiltered listing.
    public Uri? ThumbnailKey => Format == ChartFormat.Bms || Listing == ChartListing.StepMania ? Page : Thumbnail;
    public bool Installed { get; init; }
    // An empty value means the source did not report a common status for this set.
    public string Status { get; init; } = "";
    public string AlternateTitle { get; init; } = "";
    public string AlternateArtist { get; init; } = "";
    public string Tags { get; init; } = "";
    public string Origin { get; init; } = "";
    public Uri? BmsEvent { get; init; }
    public string? PendingBmsId { get; init; }
    public string? PendingBmsHash { get; init; }
    public bool CanDownload => Installed || ViaBrowser || File != null || BmsEvent != null ||
        PendingBmsId != null || PendingBmsHash != null;
    // The queue and the library must identify the same archive, even after changing
    // filters, difficulty or mirror. Never use a signed URL as a UI identifier.
    public static string OsuKey(int setId) => $"osu-{setId}";
    public string PackageKey
    {
        get
        {
            string prefix = Format == ChartFormat.OsuMania ? "osu" : Format.ToString().ToLowerInvariant();
            if (PendingBmsHash is { Length: 32 or 64 } digest && digest.All(Uri.IsHexDigit))
                return "bms-" + digest.ToLowerInvariant();
            if (SetId > 0) return Format == ChartFormat.OsuMania ? OsuKey(SetId) : $"{prefix}-{SetId}";
            if ((Page ?? File) is not { } source) return "";
            var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.AbsoluteUri)))[..24];
            return prefix + "-" + id;
        }
    }
    public ChartDifficulty[] Difficulties { get; init; } = [];
    public bool HasChartDigest => Difficulties.Any(d => d.Sha256 is { Length: 64 } || d.Md5 is { Length: 32 });
    public bool Filtered { get; init; }
    public bool RequireAllDifficulties { get; init; }
    public ChartOffer SelectDifficulty(int index) => index == -1 ? this :
        (uint)index < Difficulties.Length ? this with { Difficulties = [Difficulties[index]], Filtered = true } :
        throw new DownloadException("query");
    public string KeyLabel => string.Join(" / ", Difficulties.Select(d => d.Keys).Where(k => k > 0)
        .Distinct().Order().Select(k => $"{k}K"));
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
    public string Summary => Difficulties.Length == 0 || KeyLabel == "" && RatingLabel == ""
        ? Detail : (KeyLabel + "   " + RatingLabel).Trim();
}

public readonly record struct ChartDifficulty(int Keys, double Rating, int Id, string Name,
    double Bpm = 0, int Seconds = 0, bool VariableBpm = false, int Notes = 0, string Caption = "", int? Holds = null,
    string Sha256 = "", string Md5 = "");
