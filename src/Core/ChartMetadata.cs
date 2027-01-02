namespace YokkoNeko.Core;

public enum ChartFormat { Bms, OsuMania, OsuStandard, OsuTaiko, OsuCatch, Malody, Quaver, Etterna, Djmax, O2Jam }

// A single difficulty. Keys excludes scratch and is null before standard conversion.
// Local charts expose initial BPM and last note time. Lazer caches common BPM
// and playable length instead. Keep the two measurements distinct.
public sealed record ChartMetadata(
    ChartFormat Format,
    string Title,
    string Artist,
    string Creator,
    string Difficulty,
    int? Keys,
    int? NoteCount,
    int? HoldCount,
    double? InitialBpm,
    double? EndTimeMs,
    string? AudioName,
    string? BackgroundName,
    int? PreviewTimeMs = null,
    string? PreviewName = null,
    string? TitleUnicode = null,
    string? ArtistUnicode = null,
    int? BeatmapId = null,
    int? BeatmapSetId = null,
    bool HasScratch = false,
    string? PlayLevel = null,
    double? CommonBpm = null,
    double? PlayableLengthMs = null,
    OsuDifficulty? Osu = null,
    // Physical chart block within a multi-difficulty file, including skipped blocks.
    int DifficultyIndex = 0)
{
    public const int MaxManiaKeys = 20;
    public static bool PlayableManiaKeys(int keys) => keys is >= 1 and <= MaxManiaKeys;

    public bool IsEmpty => NoteCount == 0;
    // BMS #RANK is independent of PLAYLEVEL. -1 records a missing or invalid header.
    public int? BmsRank { get; init; }
    // Preserve the source headers independently of the nearest playable RANK.
    public BmsDifficulty? BmsDifficulty { get; init; }
    public bool SimfileSampleTrack { get; init; }
    public bool? HasBmsSamples { get; init; }
    // Five-key BMS and DJMAX Online use the centre of the seven-key layout.
    public int PlayKeys => PlayableKeys(Format, Keys ?? 0);
    public int ScratchCount { get; init; }
    public int ScratchHolds { get; init; }
    public Play.BmsLayout Bms(bool automatic = false) => Format == ChartFormat.Bms
        ? Play.BmsLayout.Resolve(Keys ?? 0, HasScratch, automatic, NoteCount ?? 0, ScratchCount) : default;
    public int LaneCount => Format == ChartFormat.Bms ? Bms().Lanes : PlayKeys;
    public static int PlayableKeys(ChartFormat format, int keys) => keys == 5 && format is ChartFormat.Bms or ChartFormat.Djmax ? 7 : keys;
    // Only for difficulty tables. Does not change chart or score identity.
    public string? BmsMd5 { get; init; }
    // Native replay lookup only. Never used for history or cache identity.
    public string? ReplayKey { get; init; }
}

public sealed record BmsDifficulty(double? Rank, double? Total, bool RankIsPercent = false, bool Bmson = false)
{
    // DEFEXRANK is relative to NORMAL. BMSON percentages already use the full table.
    public int? WindowPercent => RankIsPercent && Rank is > 0 and var rank
        ? (int)Math.Clamp(Math.Floor(rank * (Bmson ? 1 : .75)), 1, Play.BmsTiming.MaxPercent)
        : null;
    public int? NearestRank => WindowPercent is int percent
        ? (int)Math.Clamp(Math.Round(percent / 25d) - 1, 0, 4) : null;
}

public sealed record OsuDifficulty(string Source, string Tags, double CircleSize, double OverallDifficulty,
    double ApproachRate, double DrainRate, double? StarRating = null, StableBeatmap? Stable = null)
{
    public int? OnlineStatus { get; init; }
    public long AddedUtcTicks { get; init; }
    public long PlayedUtcTicks { get; init; }
    public long RankedUtcTicks { get; init; }
    public long SubmittedUtcTicks { get; init; }
}

// Cached stable values. Offsets are descriptive here and never applied to the chart clock.
public sealed record StableBeatmap(byte RankedStatus, int BeatmapId, int BeatmapSetId,
    short LocalOffsetMs, short OnlineOffsetMs, int DrainSeconds, int TotalTimeMs,
    bool Unplayed, long LastPlayedTicks, byte Grade, byte ManiaScrollSpeed, double? NoModStars);
