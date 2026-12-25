using static YokkoNeko.Core.Mods.ManiaModId;

namespace YokkoNeko.Core.Mods;

/// <summary>Construction rejects conflicts. Toggling keeps the newly selected Mod.</summary>
internal static class ManiaModCompatibility
{
    private static readonly ManiaModId[] fixedRates = [HalfTime, Daycore, DoubleTime, Nightcore];
    private static readonly ManiaModId[] variableRates = [WindUp, WindDown, AdaptiveSpeed];
    private static readonly ManiaModId[] holds = [NoRelease, HoldOff];
    private static readonly ManiaModId[] failures = [NoFail, SuddenDeath, Perfect];
    private static readonly ManiaModId[] gauges = [IidxHardGauge, Lr2HardGauge, BeatorajaHardGauge];
    private static readonly ManiaModId[] difficulties = [Easy, HardRock];
    private static readonly ManiaModId[] automation = [Autoplay, Cinema];
    private static readonly ManiaModId[] keys = [Key1, Key2, Key3, Key4, Key5, Key6, Key7, Key8, Key9, Key10];

    internal static bool IsGauge(ManiaModId id) => gauges.Contains(id);
    internal static bool IsKey(ManiaModId id) => keys.Contains(id);
    internal static bool IsFixedRate(ManiaModId id) => fixedRates.Contains(id);
    internal static bool IsVariableRate(ManiaModId id) => variableRates.Contains(id);

    // One group excludes its own members. Two groups exclude only cross-group pairs.
    private sealed record Rule(string Message, ManiaModId[] Group, ManiaModId[]? Other = null)
    {
        internal bool Matches(ManiaModId a, ManiaModId b) =>
            Other == null
                ? Group.Contains(a) && Group.Contains(b)
                : Group.Contains(a) && Other.Contains(b) || Group.Contains(b) && Other.Contains(a);

        internal void Validate(ManiaModId[] mods)
        {
            ManiaModId? first = null;
            foreach (var mod in mods)
            {
                if (!Group.Contains(mod) && Other?.Contains(mod) != true)
                    continue;
                if (first is { } previous && Matches(previous, mod))
                    throw new ArgumentException(Message, nameof(mods));
                first ??= mod;
            }
        }
    }

    private static readonly Rule fixedRate = new("Only one fixed-rate Mod may be selected.", fixedRates);
    private static readonly Rule[] remaining =
    [
        new("No Release and Hold Off are mutually exclusive.", holds),
        new("Fade In, Hidden, Cover and Flashlight are mutually exclusive.", [FadeIn, Hidden, Cover, Flashlight]),
        new("No Fail, Sudden Death and Perfect are mutually exclusive.", failures),
        new("Only one health gauge may be selected.", gauges),
        new("No Fail is incompatible with hard health gauges.", [NoFail], gauges),
        new("No Pause and No Fail are mutually exclusive.", [NoPause, NoFail]),
        new("Easy and Hard Rock are mutually exclusive.", difficulties),
        new("Difficulty Adjust is incompatible with Easy and Hard Rock.", [DifficultyAdjust], difficulties),
        new("Autoplay and Cinema are mutually exclusive.", automation),
        new("Only one Mania key conversion Mod may be selected.", keys),
        new("Wind Up, Wind Down and Adaptive Speed are mutually exclusive.", variableRates),
        new("Fixed and dynamic rate Mods are mutually exclusive.", fixedRates, variableRates),
        new("Adaptive Speed is incompatible with automation Mods.", [AdaptiveSpeed], automation),
        new("Invert is incompatible with Hold Off and No Release.", [Invert], holds),
        new("Cinema is incompatible with fail-condition Mods.", [Cinema], [.. failures, AccuracyChallenge]),
        new("Accuracy Challenge is incompatible with Easy, No Fail and Perfect.", [AccuracyChallenge], [Easy, NoFail, Perfect]),
    ];

    // Check fixed-rate exclusivity before interpreting the selected speed limits.
    internal static void ValidateFixedRate(ManiaModId[] mods) => fixedRate.Validate(mods);

    internal static void ValidateRemaining(ManiaModId[] mods)
    {
        foreach (var rule in remaining)
            rule.Validate(mods);
    }

    internal static bool Conflicts(ManiaModId a, ManiaModId b)
    {
        if (a == b) return false;
        if (fixedRate.Matches(a, b)) return true;
        foreach (var rule in remaining)
            if (rule.Matches(a, b)) return true;
        return false;
    }
}
