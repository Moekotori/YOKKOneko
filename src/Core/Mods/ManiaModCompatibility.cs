using static YokkoNeko.Core.Mods.ManiaModId;

namespace YokkoNeko.Core.Mods;

/// <summary>Construction rejects conflicts. Toggling keeps the newly selected Mod.</summary>
public static class ManiaModCompatibility
{
    private static readonly ManiaModId[] fixedRates = [HalfTime, Daycore, DoubleTime, Nightcore];
    private static readonly ManiaModId[] variableRates = [WindUp, WindDown, AdaptiveSpeed];
    private static readonly ManiaModId[] drills = [DrillJack, DrillChord, DrillSwitch, DrillHold];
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

    private static readonly Rule fixedRate = new("issue.mods.rate_choice", fixedRates);
    private static readonly Rule[] remaining =
    [
        new("issue.mods.holds", holds),
        new("issue.mods.drill_conflict", drills),
        new("issue.mods.drill_conflict", drills, [HoldOff, Invert]),
        new("issue.mods.visibility", [FadeIn, Hidden, Cover, Flashlight]),
        new("issue.mods.failure", failures),
        new("issue.mods.gauge", gauges),
        new("issue.mods.gauge_fail", [NoFail], gauges),
        new("issue.mods.pause_fail", [NoPause, NoFail]),
        new("issue.mods.difficulty", difficulties),
        new("issue.mods.adjust", [DifficultyAdjust], difficulties),
        new("issue.mods.auto", automation),
        new("issue.mods.key_choice", keys),
        new("issue.mods.vary_choice", variableRates),
        new("issue.mods.rates", fixedRates, variableRates),
        new("issue.mods.adaptive_auto", [AdaptiveSpeed], automation),
        new("issue.mods.invert", [Invert], holds),
        new("issue.mods.cinema", [Cinema], [.. failures, AccuracyChallenge]),
        new("issue.mods.accuracy", [AccuracyChallenge], [Easy, NoFail, Perfect]),
    ];

    // Check fixed-rate exclusivity before interpreting the selected speed limits.
    internal static void ValidateFixedRate(ManiaModId[] mods) => fixedRate.Validate(mods);

    internal static void ValidateRemaining(ManiaModId[] mods)
    {
        foreach (var rule in remaining)
            rule.Validate(mods);
    }

    public static bool Conflicts(ManiaModId a, ManiaModId b)
    {
        if (a == b) return false;
        if (fixedRate.Matches(a, b)) return true;
        foreach (var rule in remaining)
            if (rule.Matches(a, b)) return true;
        return false;
    }
}
