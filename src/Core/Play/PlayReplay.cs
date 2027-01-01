using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// External inputs use the source file's origin. Local recordings already use the judged timeline.
public sealed class PlayReplay
{
    private readonly PlayInput[] inputs;
    private readonly int[]? laneMap;
    private readonly StableFrameClock samples;
    private readonly int requiredKeys;
    public ReadOnlySpan<PlayInput> Inputs => inputs;
    // Source column -> played column, when a recorded layout overrides the local shuffle.
    public ReadOnlySpan<int> LaneMap => laneMap;
    public ChartFormat Format { get; }
    public string ChartKey { get; }
    public string Player { get; }
    public int? Keys { get; }
    public JudgementProfile Profile { get; }
    public ManiaModSet Mods { get; }
    public bool UsesChartTime { get; init; }
    public double OriginOffset(double chartOffsetMs) => UsesChartTime ? 0 : chartOffsetMs;
    public StableFrameClock StableClock(double chartOffsetMs, int adjustmentMs = 0) =>
        samples.Shift(OriginOffset(chartOffsetMs) - adjustmentMs);
    public int RequiredLanes => requiredKeys;
    public int? RecordedOffsetMs { get; init; }
    public double? StoppedAtMs { get; init; }
    public long PlayedAt { get; init; }
    // Display-only statistics from the file. Session and study consume only the input stream.
    public Result? RecordedResult { get; init; }

    public ReplayTimeline Timeline(double chartOffsetMs) => new(inputs, samples, OriginOffset(chartOffsetMs));
    public double LastFrameMs(double chartOffsetMs) => Timeline(chartOffsetMs).LastFrameMs;
    public double AdjacentFrame(double chartTimeMs, double chartOffsetMs, bool forward) =>
        Timeline(chartOffsetMs).AdjacentFrame(chartTimeMs, forward);

    public PlayReplay(ChartFormat format, string chartKey, string player, int? keys,
        JudgementProfile profile, ManiaModSet mods, ReadOnlySpan<PlayInput> events, bool local = false,
        ReadOnlySpan<int> laneMap = default, ReadOnlySpan<int> sampleTimes = default)
    {
        bool bms = format == ChartFormat.Bms && keys is 5 or 6 or 8 or 9 or 10 or 12 or 14 or 16;
        bool djmax = format == ChartFormat.Djmax && keys is 6 or 8 or 10;
        bool mania = format == ChartFormat.OsuMania && (keys == null || ChartMetadata.PlayableManiaKeys(keys.Value));
        if (events.IsEmpty && !local || !profile.IsValid() || mods.IsAutomation ||
            !mania && !bms && !djmax && keys is not (null or 4 or 7))
            throw new InvalidDataException("issue.replay.settings");
        if (mods.KeyConversionTarget != null || mods.HasDualStages)
            throw new InvalidDataException("issue.replay.coop");
        if (!laneMap.IsEmpty)
        {
            if (laneMap.Length != keys) throw new InvalidDataException("issue.replay.layout");
            int seen = 0;
            foreach (int lane in laneMap)
            {
                if ((uint)lane >= laneMap.Length || (seen & (1 << lane)) != 0)
                    throw new InvalidDataException("issue.replay.order");
                seen |= 1 << lane;
            }
            this.laneMap = laneMap.ToArray();
        }
        double previous = double.NegativeInfinity;
        int limit = keys ?? (mania ? ChartMetadata.MaxManiaKeys : 7);
        foreach (var input in events)
        {
            if (!double.IsFinite(input.TimeMs) || input.TimeMs < previous || input.TimeMs is < -60000 or > 86460000 ||
                (uint)input.Lane >= limit ||
                input.RegripCode != 0 && (!local || input.Down || input.Lane != 0 || (uint)input.RegripCode > 1 << limit))
                throw new InvalidDataException("issue.replay.lane");
            previous = input.TimeMs;
            requiredKeys = Math.Max(requiredKeys, input.Lane + 1);
        }
        inputs = events.ToArray();
        samples = new(sampleTimes);
        Format = format;
        ChartKey = chartKey;
        Player = player.Length > 160 ? player[..160] : player;
        Keys = keys;
        Profile = profile;
        Mods = mods;
        UsesChartTime = local;
    }

    public void ValidateKeys(int keys)
    {
        if (Keys != null && Keys != keys || requiredKeys > keys)
            throw new InvalidDataException("issue.replay.keys");
    }
}
