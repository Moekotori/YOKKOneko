using YokkoNeko.Core.Mods;

namespace YokkoNeko.Core.Play;

// External inputs use the source file's origin. Local recordings already use the judged timeline.
public sealed class PlayReplay
{
    private readonly PlayInput[] inputs;
    private readonly int requiredKeys;
    public ReadOnlySpan<PlayInput> Inputs => inputs;
    public ChartFormat Format { get; }
    public string ChartKey { get; }
    public string Player { get; }
    public int? Keys { get; }
    public JudgementProfile Profile { get; }
    public ManiaModSet Mods { get; }
    public bool UsesChartTime { get; }

    public PlayReplay(ChartFormat format, string chartKey, string player, int? keys,
        JudgementProfile profile, ManiaModSet mods, ReadOnlySpan<PlayInput> events, bool local = false)
    {
        bool bms = local && format == ChartFormat.Bms && keys is 5 or 6 or 8 or 9 or 10 or 12 or 14 or 16;
        if (events.IsEmpty && !local || !profile.IsValid() || mods.IsAutomation || !bms && keys is not (null or 4 or 7))
            throw new InvalidDataException("回放没有可用的按键或判定配置");
        double previous = double.NegativeInfinity;
        foreach (var input in events)
        {
            if (!double.IsFinite(input.TimeMs) || input.TimeMs < previous || input.TimeMs is < -60000 or > 86460000 ||
                (uint)input.Lane >= (keys ?? 7) ||
                input.RegripCode != 0 && (!local || input.Down || input.Lane != 0 || (uint)input.RegripCode > 1 << (keys ?? 7)))
                throw new InvalidDataException("回放轨道或时间无效");
            previous = input.TimeMs;
            requiredKeys = Math.Max(requiredKeys, input.Lane + 1);
        }
        inputs = events.ToArray();
        Format = format;
        ChartKey = chartKey;
        Player = player;
        Keys = keys;
        Profile = profile;
        Mods = mods;
        UsesChartTime = local;
    }

    public void ValidateKeys(int keys)
    {
        if (Keys != null && Keys != keys || requiredKeys > keys)
            throw new InvalidDataException("回放与谱面键数不符");
    }
}
