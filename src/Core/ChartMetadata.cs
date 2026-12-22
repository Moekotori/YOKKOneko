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
}

public sealed record OsuDifficulty(string Source, string Tags, double CircleSize, double OverallDifficulty,
    double ApproachRate, double DrainRate, double? StarRating = null, StableBeatmap? Stable = null);

// Cached stable values. Offsets are descriptive here and never applied to the chart clock.
public sealed record StableBeatmap(byte RankedStatus, int BeatmapId, int BeatmapSetId,
    short LocalOffsetMs, short OnlineOffsetMs, int DrainSeconds, int TotalTimeMs,
    bool Unplayed, long LastPlayedTicks, byte Grade, byte ManiaScrollSpeed, double? NoModStars);
