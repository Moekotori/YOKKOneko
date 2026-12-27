using System.Globalization;

namespace YokkoNeko.Core.Mods;

internal static class ManiaModText
{
    internal static string Fingerprint(ManiaModSet set) => set.IsEmpty
        ? "nm"
        : string.Join(
            '+',
            set.Mods.Select(mod =>
            {
                string key = OsuManiaModParityCatalog.Get(mod).Key;
                return mod switch
                {
                    ManiaModId.Random =>
                        $"{key}:{set.RandomSeed}",
                    ManiaModId.Cover =>
                        $"{key}:"
                        + set.CoverCoverage.ToString(
                            "R",
                            CultureInfo.InvariantCulture)
                        + ":"
                        + (set.CoverDirection
                           == ManiaCoverDirection.AlongScroll
                            ? "along"
                            : "against"),
                    ManiaModId.Flashlight =>
                        $"{key}:"
                        + set.FlashlightSizeMultiplier.ToString(
                            "R",
                            CultureInfo.InvariantCulture)
                        + ":"
                        + (set.FlashlightComboBasedSize
                            ? "combo"
                            : "fixed"),
                    ManiaModId.AccuracyChallenge =>
                        $"{key}:"
                        + set.AccuracyChallengeMinimum.ToString(
                            "R",
                            CultureInfo.InvariantCulture)
                        + ":"
                        + (set.AccuracyChallengeMode
                           == ManiaAccuracyMode.MaximumAchievable
                            ? "maximum"
                            : "standard"),
                    ManiaModId.Perfect
                        when set.PerfectRequirePerfectHits =>
                        $"{key}:require-perfect",
                    ManiaModId.HalfTime
                        or ManiaModId.DoubleTime
                        when !set.FixedRateSpeedChange.Equals(
                                  ManiaModSet.DefaultFixedRateFor(mod))
                             || set.FixedRateAdjustPitch =>
                        $"{key}:"
                        + set.FixedRateSpeedChange.ToString(
                            "R",
                            CultureInfo.InvariantCulture)
                        + ":"
                        + (set.FixedRateAdjustPitch
                            ? "pitch"
                            : "tempo"),
                    ManiaModId.Daycore
                        or ManiaModId.Nightcore
                        when !set.FixedRateSpeedChange.Equals(
                            ManiaModSet.DefaultFixedRateFor(mod)) =>
                        $"{key}:"
                        + set.FixedRateSpeedChange.ToString(
                            "R",
                            CultureInfo.InvariantCulture),
                    ManiaModId.DifficultyAdjust =>
                        $"{key}:hp="
                        + formatOptional(
                            set.DifficultyAdjustDrainRate)
                        + ":od="
                        + formatOptional(
                            set.DifficultyAdjustOverallDifficulty)
                        + ":"
                        + (set.DifficultyAdjustExtendedLimits
                            ? "extended"
                            : "normal"),
                    ManiaModId.Muted =>
                        $"{key}:"
                        + (set.MutedInverse ? "inverse" : "normal")
                        + ":"
                        + (set.MutedMetronome ? "metronome" : "no-metronome")
                        + $":combo={set.MutedComboCount}:"
                        + (set.MutedAffectsHitSounds
                            ? "hitsounds"
                            : "music-only"),
                    ManiaModId.WindUp or ManiaModId.WindDown =>
                        $"{key}:"
                        + set.TimeRampInitialRate.ToString(
                            "R",
                            CultureInfo.InvariantCulture)
                        + ">"
                        + set.TimeRampFinalRate.ToString(
                            "R",
                            CultureInfo.InvariantCulture)
                        + ":"
                        + (set.TimeRampAdjustPitch
                            ? "pitch"
                            : "tempo"),
                    ManiaModId.AdaptiveSpeed =>
                        $"{key}:initial="
                        + set.AdaptiveInitialRate.ToString(
                            "R",
                            CultureInfo.InvariantCulture)
                        + ":"
                        + (set.AdaptiveAdjustPitch ? "pitch" : "tempo"),
                    ManiaModId.NoPause =>
                        $"{key}:{set.NoPauseAllowedPauses}",
                    _ => key,
                };
            }));

    internal static IReadOnlyList<string> DisplayLabels(ManiaModSet set) =>
        set.Mods.Select(mod =>
            mod switch
            {
                ManiaModId.Random => $"RD #{set.RandomSeed}",
                ManiaModId.Cover =>
                    $"CO {set.CoverCoverage * 100:0}% "
                    + (set.CoverDirection == ManiaCoverDirection.AlongScroll
                        ? "ALONG"
                        : "AGAINST"),
                ManiaModId.Flashlight =>
                    $"FL {set.FlashlightSizeMultiplier:0.00}×"
                    + (set.FlashlightComboBasedSize ? " COMBO" : string.Empty),
                ManiaModId.AccuracyChallenge =>
                    "AC "
                    + (set.AccuracyChallengeMinimum * 100).ToString(
                        "0.0",
                        CultureInfo.InvariantCulture)
                    + "% "
                    + (set.AccuracyChallengeMode
                       == ManiaAccuracyMode.MaximumAchievable
                        ? "MAX"
                        : "CURRENT"),
                ManiaModId.Perfect
                    when set.PerfectRequirePerfectHits => "PF MAX",
                ManiaModId.HalfTime
                    or ManiaModId.Daycore
                    or ManiaModId.DoubleTime
                    or ManiaModId.Nightcore
                    when !set.FixedRateSpeedChange.Equals(
                              ManiaModSet.DefaultFixedRateFor(mod))
                         || set.FixedRateAdjustPitch =>
                    $"{OsuManiaModParityCatalog.Get(mod).Acronym} "
                    + $"{set.FixedRateSpeedChange:0.00##}×"
                    + (set.FixedRateAdjustPitch ? " PITCH" : string.Empty),
                ManiaModId.DifficultyAdjust =>
                    difficultyAdjustDisplayLabel(set),
                ManiaModId.Muted =>
                    $"MU {(set.MutedInverse ? "IN" : "OUT")}{set.MutedComboCount}"
                    + (set.MutedMetronome ? " MET" : string.Empty)
                    + (set.MutedAffectsHitSounds ? " KEYS" : string.Empty),
                ManiaModId.WindUp or ManiaModId.WindDown =>
                    $"{OsuManiaModParityCatalog.Get(mod).Acronym} "
                    + $"{set.TimeRampInitialRate:0.00}→{set.TimeRampFinalRate:0.00}"
                    + (set.TimeRampAdjustPitch ? " PITCH" : " TEMPO"),
                ManiaModId.AdaptiveSpeed =>
                    $"AS {set.AdaptiveInitialRate:0.00}"
                    + (set.AdaptiveAdjustPitch ? " PITCH" : " TEMPO"),
                ManiaModId.NoPause =>
                    $"NP {set.NoPauseAllowedPauses}",
                _ => OsuManiaModParityCatalog.Get(mod).Acronym,
            })
            .ToArray();

    private static string formatOptional(double? value) =>
        value?.ToString("R", CultureInfo.InvariantCulture) ?? "map";

    private static string difficultyAdjustDisplayLabel(ManiaModSet set)
    {
        string hp = set.DifficultyAdjustDrainRate is double drain
            ? " HP"
              + drain.ToString("0.0", CultureInfo.InvariantCulture)
            : string.Empty;
        string od =
            set.DifficultyAdjustOverallDifficulty is double difficulty
                ? " OD"
                  + difficulty.ToString(
                      "0.0",
                      CultureInfo.InvariantCulture)
                : string.Empty;
        return hp.Length == 0 && od.Length == 0
            ? "DA"
            : "DA" + hp + od;
    }
}
