namespace YokkoNeko.Core;

public enum ChartFormat { Bms, OsuMania, OsuStandard, OsuTaiko, OsuCatch, Malody, Quaver, Etterna }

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
    public bool IsEmpty => NoteCount == 0;
    // BMS #RANK is independent of PLAYLEVEL. -1 records a missing or invalid header.
    public int? BmsRank { get; init; }
    public bool? HasBmsSamples { get; init; }
    // Selection filters group five-key BMS with 7K. Actual input widths include manual scratches.
    public int PlayKeys => PlayableKeys(Format, Keys ?? 0);
    public int ScratchCount { get; init; }
    public int ScratchHolds { get; init; }
    public Play.BmsLayout Bms(bool automatic = false) => Format == ChartFormat.Bms
        ? Play.BmsLayout.Resolve(Keys ?? 0, HasScratch, automatic, NoteCount ?? 0, ScratchCount) : default;
    public int LaneCount => Format == ChartFormat.Bms ? Bms().Lanes : PlayKeys;
    public static int PlayableKeys(ChartFormat format, int keys) => format == ChartFormat.Bms && keys == 5 ? 7 : keys;
    // Native replay lookup only. Never used for history or cache identity.
    public string? ReplayKey { get; init; }
}

public sealed record OsuDifficulty(string Source, string Tags, double CircleSize, double OverallDifficulty,
    double ApproachRate, double DrainRate, double? StarRating = null, StableBeatmap? Stable = null);

// Cached stable values. Offsets are descriptive here and never applied to the chart clock.
public sealed record StableBeatmap(byte RankedStatus, int BeatmapId, int BeatmapSetId,
    short LocalOffsetMs, short OnlineOffsetMs, int DrainSeconds, int TotalTimeMs,
    bool Unplayed, long LastPlayedTicks, byte Grade, byte ManiaScrollSpeed, double? NoModStars);
