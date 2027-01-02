using YokkoNeko.Core;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import.Replays;

public enum ReplaySource { Osu, Quaver, Malody, Etterna, Beatoraja, Yokko, Neko }

// Display data supplied by the recorder. Never used to identify a difficulty or grant a score.
public sealed record ReplaySummary(int Score, int Combo, string? Title = null, string? Difficulty = null)
{
    // Fraction for the standings. Null also identifies old cache rows, -1 means unavailable.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? Accuracy { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? O2JamScore { get; init; }
    public ReplaySummary Bounded() => this with
    {
        Title = Title is { Length: > 256 } ? Title[..256] : Title,
        Difficulty = Difficulty is { Length: > 160 } ? Difficulty[..160] : Difficulty
    };
}

// Only this small summary is retained by the browser. In particular, BMS key codes
// cannot be mapped to physical lanes before we know the matched chart's layout.
public sealed record ReplayHeader(ReplaySource Source, string ChartKey, ChartFormat? Format,
    int? Keys, int RequiredLanes, string Player, string Rules, string Mods, int Events, long PlayedAt)
{
    public bool Failed { get; init; }
    public ReplaySummary? Summary { get; init; }

    public static ReplayHeader From(ReplaySource source, PlayReplay replay) =>
        new(source, replay.ChartKey, replay.Format, replay.Keys, replay.RequiredLanes,
            replay.Player, replay.Profile.Label(), string.Join(" ", replay.Mods.DisplayLabels),
            replay.Inputs.Length, replay.PlayedAt) { Failed = replay.StoppedAtMs.HasValue };
}

public sealed record ReplayRecording(ReplayHeader Header, Func<ChartMetadata, PlayReplay> Bind)
{
    internal PlayReplay? Original { get; private init; }
    // Validated InputData basename. The archive replaces it with a content digest.
    public string? EtternaFileName { get; internal init; }

    internal static ReplayRecording Direct(ReplaySource source, PlayReplay replay, ReplaySummary? summary = null) =>
        new(ReplayHeader.From(source, replay) with { Summary = summary?.Bounded() }, _ => replay) { Original = replay };
}
