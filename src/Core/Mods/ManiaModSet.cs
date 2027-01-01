namespace YokkoNeko.Core.Mods;

/// <summary>
/// Immutable, canonically ordered set of Mania Mods selected for one gameplay
/// session. Configurable values are carried in the canonical fingerprint
/// without changing the stable Mod identifiers.
/// </summary>
public sealed class ManiaModSet : IEquatable<ManiaModSet>
{
    public const double MinimumFixedRate = .1;
    public const double MaximumFixedRate = 3;
    private readonly ManiaModId[] mods;

    public static ManiaModSet Empty { get; } = new([]);

    public ManiaModSet(
        IEnumerable<ManiaModId> mods,
        int? randomSeed = null,
        double coverCoverage = 0.5,
        ManiaCoverDirection coverDirection =
            ManiaCoverDirection.AlongScroll,
        double flashlightSizeMultiplier = 1,
        bool flashlightComboBasedSize = false,
        double accuracyChallengeMinimum = 0.9,
        ManiaAccuracyMode accuracyChallengeMode =
            ManiaAccuracyMode.MaximumAchievable,
        double? difficultyAdjustDrainRate = null,
        double? difficultyAdjustOverallDifficulty = null,
        bool difficultyAdjustExtendedLimits = false,
        bool mutedInverse = false,
        bool mutedMetronome = true,
        int mutedComboCount = 100,
        bool mutedAffectsHitSounds = true,
        double? timeRampInitialRate = null,
        double? timeRampFinalRate = null,
        bool timeRampAdjustPitch = true,
        double adaptiveInitialRate = 1,
        bool adaptiveAdjustPitch = true,
        bool perfectRequirePerfectHits = false,
        double? fixedRateSpeedChange = null,
        bool fixedRateAdjustPitch = false,
        int noPauseAllowedPauses = 0)
    {
        ArgumentNullException.ThrowIfNull(mods);
        this.mods = mods.Distinct()
                        .OrderBy(static mod => mod)
                        .ToArray();
        Mods = Array.AsReadOnly(this.mods);
        foreach (var id in this.mods)
            if (id is >= ManiaModId.DrillJack and <= ManiaModId.DrillHold) Drill = id;
        RandomSeed = Contains(ManiaModId.Random)
            ? randomSeed ?? 0
            : null;
        if (!double.IsFinite(coverCoverage)
            || coverCoverage is < 0.2 or > 0.8)
        {
            throw new ArgumentOutOfRangeException(
                nameof(coverCoverage),
                "issue.mods.cover_range");
        }
        if (!double.IsFinite(flashlightSizeMultiplier)
            || flashlightSizeMultiplier is < 0.5 or > 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(flashlightSizeMultiplier),
                "issue.mods.light_range");
        }
        CoverCoverage = Contains(ManiaModId.Cover)
            ? coverCoverage
            : 0.5;
        CoverDirection = Contains(ManiaModId.Cover)
            ? coverDirection
            : ManiaCoverDirection.AlongScroll;
        FlashlightSizeMultiplier = Contains(ManiaModId.Flashlight)
            ? flashlightSizeMultiplier
            : 1;
        FlashlightComboBasedSize = Contains(ManiaModId.Flashlight)
                                   && flashlightComboBasedSize;
        if (!double.IsFinite(accuracyChallengeMinimum)
            || accuracyChallengeMinimum is < 0.6 or > 0.999)
        {
            throw new ArgumentOutOfRangeException(
                nameof(accuracyChallengeMinimum),
                "issue.mods.accuracy_range");
        }
        AccuracyChallengeMinimum =
            Contains(ManiaModId.AccuracyChallenge)
                ? accuracyChallengeMinimum
                : 0.9;
        AccuracyChallengeMode =
            Contains(ManiaModId.AccuracyChallenge)
                ? accuracyChallengeMode
                : ManiaAccuracyMode.MaximumAchievable;
        PerfectRequirePerfectHits =
            Contains(ManiaModId.Perfect)
            && perfectRequirePerfectHits;
        validateDifficultyAdjustValue(
            difficultyAdjustDrainRate,
            0,
            difficultyAdjustExtendedLimits ? 11 : 10,
            nameof(difficultyAdjustDrainRate));
        validateDifficultyAdjustValue(
            difficultyAdjustOverallDifficulty,
            difficultyAdjustExtendedLimits ? -15 : 0,
            difficultyAdjustExtendedLimits ? 15 : 10,
            nameof(difficultyAdjustOverallDifficulty));
        DifficultyAdjustDrainRate =
            Contains(ManiaModId.DifficultyAdjust)
                ? difficultyAdjustDrainRate
                : null;
        DifficultyAdjustOverallDifficulty =
            Contains(ManiaModId.DifficultyAdjust)
                ? difficultyAdjustOverallDifficulty
                : null;
        DifficultyAdjustExtendedLimits =
            Contains(ManiaModId.DifficultyAdjust)
            && difficultyAdjustExtendedLimits;
        if (mutedComboCount is < 0 or > 500
            || mutedInverse && mutedComboCount == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(mutedComboCount),
                "issue.mods.mute_range");
        }
        MutedInverse = Contains(ManiaModId.Muted)
                       && mutedInverse;
        MutedMetronome = !Contains(ManiaModId.Muted)
                         || mutedMetronome;
        MutedComboCount = Contains(ManiaModId.Muted)
            ? mutedComboCount
            : 100;
        MutedAffectsHitSounds = !Contains(ManiaModId.Muted)
                               || mutedAffectsHitSounds;
        bool windUp = Contains(ManiaModId.WindUp);
        bool windDown = Contains(ManiaModId.WindDown);
        double initialRate = timeRampInitialRate ?? 1;
        double finalRate = timeRampFinalRate
                           ?? (windDown ? 0.75 : 1.5);
        if (windUp || windDown)
        {
            double initialMinimum = windUp ? 0.5 : 0.51;
            double initialMaximum = windUp ? 1.99 : 2;
            double finalMinimum = windUp ? 0.51 : 0.5;
            double finalMaximum = windUp ? 2 : 1.99;
            if (!double.IsFinite(initialRate)
                || initialRate < initialMinimum
                || initialRate > initialMaximum)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeRampInitialRate),
                    Issue.With("issue.mods.initial_range", $"{initialMinimum}", $"{initialMaximum}"));
            }
            if (!double.IsFinite(finalRate)
                || finalRate < finalMinimum
                || finalRate > finalMaximum)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeRampFinalRate),
                    Issue.With("issue.mods.final_range", $"{finalMinimum}", $"{finalMaximum}"));
            }
            if (windUp && initialRate >= finalRate
                || windDown && initialRate <= finalRate)
            {
                throw new ArgumentException(
                    "issue.mods.wind",
                    nameof(timeRampFinalRate));
            }
        }
        TimeRampInitialRate = windUp || windDown
            ? initialRate
            : 1;
        TimeRampFinalRate = windUp || windDown
            ? finalRate
            : 1;
        TimeRampAdjustPitch = (windUp || windDown)
                              && timeRampAdjustPitch;
        bool adaptive = Contains(ManiaModId.AdaptiveSpeed);
        if (adaptive
            && (!double.IsFinite(adaptiveInitialRate)
                || adaptiveInitialRate is < 0.5 or > 2))
        {
            throw new ArgumentOutOfRangeException(
                nameof(adaptiveInitialRate),
                Issue.With("issue.mods.initial_range", "0.5", "2"));
        }
        AdaptiveInitialRate = adaptive ? adaptiveInitialRate : 1;
        AdaptiveAdjustPitch = adaptive && adaptiveAdjustPitch;
        if (noPauseAllowedPauses is < 0 or > 10)
        {
            throw new ArgumentOutOfRangeException(
                nameof(noPauseAllowedPauses),
                "issue.mods.pauses");
        }
        NoPauseAllowedPauses = Contains(ManiaModId.NoPause)
            ? noPauseAllowedPauses
            : 0;

        ManiaModCompatibility.ValidateFixedRate(this.mods);
        ManiaModId? fixedRateMod = FixedRateMod;
        if (fixedRateMod is ManiaModId selectedFixedRateMod)
        {
            double speedChange =
                fixedRateSpeedChange
                ?? DefaultFixedRateFor(selectedFixedRateMod);
            // Target BPM can be less than a hundredth away from normal speed.
            double minimum = isSlowRateMod(selectedFixedRateMod)
                ? MinimumFixedRate
                : Math.BitIncrement(1d);
            double maximum = isSlowRateMod(selectedFixedRateMod)
                ? Math.BitDecrement(1d)
                : MaximumFixedRate;
            if (!double.IsFinite(speedChange)
                || speedChange < minimum
                || speedChange > maximum)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fixedRateSpeedChange),
                    Issue.With("issue.mods.rate_range", $"{minimum:0.00}", $"{maximum:0.00}"));
            }

            FixedRateSpeedChange = speedChange;
            FixedRateAdjustPitch =
                selectedFixedRateMod is ManiaModId.HalfTime
                    or ManiaModId.DoubleTime
                && fixedRateAdjustPitch;
        }
        else
        {
            FixedRateSpeedChange = 1;
            FixedRateAdjustPitch = false;
        }

        ManiaModCompatibility.ValidateRemaining(this.mods);
    }

    public IReadOnlyList<ManiaModId> Mods { get; }

    public ManiaModId? Drill { get; }
    public int? RandomSeed { get; }

    public double CoverCoverage { get; }

    public ManiaCoverDirection CoverDirection { get; }

    public double FlashlightSizeMultiplier { get; }

    public bool FlashlightComboBasedSize { get; }

    public double AccuracyChallengeMinimum { get; }

    public ManiaAccuracyMode AccuracyChallengeMode { get; }

    public bool PerfectRequirePerfectHits { get; }

    public double? DifficultyAdjustDrainRate { get; }

    public double? DifficultyAdjustOverallDifficulty { get; }

    public bool DifficultyAdjustExtendedLimits { get; }

    public bool MutedInverse { get; }

    public bool MutedMetronome { get; }

    public int MutedComboCount { get; }

    public bool MutedAffectsHitSounds { get; }

    public double TimeRampInitialRate { get; }

    public double TimeRampFinalRate { get; }

    public bool TimeRampAdjustPitch { get; }

    public double AdaptiveInitialRate { get; }

    public bool AdaptiveAdjustPitch { get; }

    public double FixedRateSpeedChange { get; }

    public bool FixedRateAdjustPitch { get; }

    public int NoPauseAllowedPauses { get; }

    public ManiaGaugeMode GaugeMode => mods
        .Where(ManiaModCompatibility.IsGauge)
        .Select(static mod => mod switch
        {
            ManiaModId.IidxHardGauge => ManiaGaugeMode.IidxHard,
            ManiaModId.Lr2HardGauge => ManiaGaugeMode.Lr2Hard,
            ManiaModId.BeatorajaHardGauge => ManiaGaugeMode.BeatorajaHard,
            _ => ManiaGaugeMode.Yokko,
        })
        .FirstOrDefault();

    public bool HasTimeRamp =>
        Contains(ManiaModId.WindUp)
        || Contains(ManiaModId.WindDown);

    public bool HasAdaptiveSpeed =>
        Contains(ManiaModId.AdaptiveSpeed);

    public ManiaModId? FixedRateMod => mods
        .Where(ManiaModCompatibility.IsFixedRate)
        .Select(static mod => (ManiaModId?)mod)
        .FirstOrDefault();

    public ManiaModId? PlaybackRateMod => HasDynamicRate
        ? mods.First(ManiaModCompatibility.IsVariableRate)
        : FixedRateMod;

    public bool HasDualStages => Contains(ManiaModId.DualStages);

    public bool HasDynamicRate => HasTimeRamp || HasAdaptiveSpeed;

    public int? KeyConversionTarget => mods
        .Where(ManiaModCompatibility.IsKey)
        .Select(static mod => mod switch
        {
            ManiaModId.Key1 => 1,
            ManiaModId.Key2 => 2,
            ManiaModId.Key3 => 3,
            ManiaModId.Key4 => 4,
            ManiaModId.Key5 => 5,
            ManiaModId.Key6 => 6,
            ManiaModId.Key7 => 7,
            ManiaModId.Key8 => 8,
            ManiaModId.Key9 => 9,
            ManiaModId.Key10 => 10,
            _ => (int?)null,
        })
        .FirstOrDefault();

    public bool IsEmpty => mods.Length == 0;

    public double PlaybackRate =>
        HasTimeRamp
            ? TimeRampInitialRate
            : HasAdaptiveSpeed
                ? AdaptiveInitialRate
                : mods.Any(ManiaModCompatibility.IsFixedRate)
                    ? FixedRateSpeedChange
                    : 1;

    /// <summary>
    /// Playback-rate multiplier applied to osu!lazer Mania hit windows.
    /// At the pinned upstream baseline only the fixed-rate Mania Mods implement
    /// IManiaRateAdjustmentMod; WU, WD and AS leave hit windows unchanged.
    /// </summary>
    public double HitWindowSpeedMultiplier =>
        HasDynamicRate ? 1 : PlaybackRate;

    public bool ChangesAudioPitch =>
        Contains(ManiaModId.Nightcore)
        || Contains(ManiaModId.Daycore)
        || FixedRateAdjustPitch
        || HasTimeRamp && TimeRampAdjustPitch
        || HasAdaptiveSpeed && AdaptiveAdjustPitch;

    /// <summary>
    /// Fixed frequency adjustment used by lazer Daycore and Nightcore.
    /// Their configurable speed is completed with an independent tempo
    /// adjustment while pitch remains at the Mod's default frequency.
    /// </summary>
    public double? FixedAudioFrequencyScale =>
        Contains(ManiaModId.Daycore)
            ? 0.75
            : Contains(ManiaModId.Nightcore)
                ? 1.5
                : null;

    public double PlaybackRateAt(
        double timeMilliseconds,
        double firstObjectTimeMilliseconds,
        double lastObjectTimeMilliseconds)
    {
        if (!HasTimeRamp)
            return PlaybackRate;

        double finalRateTime = firstObjectTimeMilliseconds
                               + 0.75
                               * (lastObjectTimeMilliseconds
                                  - firstObjectTimeMilliseconds);
        double amount =
            (timeMilliseconds - firstObjectTimeMilliseconds)
            / Math.Max(1, finalRateTime - firstObjectTimeMilliseconds);
        double rate = TimeRampInitialRate
                      + (TimeRampFinalRate - TimeRampInitialRate)
                      * Math.Clamp(amount, 0, 1);
        return Math.Round(rate, 2);
    }

    public bool IsAutomation => IsDeveloperAutoplay || IsCinema;

    public bool IsDeveloperAutoplay =>
        Contains(ManiaModId.Autoplay);

    public bool IsCinema => Contains(ManiaModId.Cinema);

    public double HitWindowDifficultyMultiplier =>
        Contains(ManiaModId.Easy)
            ? 1 / 1.4
            : Contains(ManiaModId.HardRock)
                ? 1.4
                : 1;

    /// <summary>
    /// Multiplier applied to lazer's rounded score-without-Mods value.
    /// Source: ppy/osu
    /// osu.Game.Rulesets.Mania/Scoring/ManiaScoreMultiplierCalculator.cs
    /// commit 9f227ed28b6c8ba46dfea1f000f778d8b2827ad0 (MIT).
    /// </summary>
    public double ScoreMultiplier => mods.Aggregate(
        1d,
        (multiplier, mod) =>
            multiplier * scoreMultiplierFor(mod));

    public double EffectiveOverallDifficulty(double beatmapValue) =>
        Contains(ManiaModId.DifficultyAdjust)
            ? DifficultyAdjustOverallDifficulty ?? beatmapValue
            : beatmapValue;

    public double EffectiveDrainRate(double beatmapValue)
    {
        if (Contains(ManiaModId.DifficultyAdjust))
            return DifficultyAdjustDrainRate ?? beatmapValue;

        if (Contains(ManiaModId.Easy))
            return beatmapValue * 0.5;

        return Contains(ManiaModId.HardRock)
            ? Math.Min(10, beatmapValue * 1.4)
            : beatmapValue;
    }

    private double scoreMultiplierFor(ManiaModId mod)
        => mod switch
        {
            ManiaModId.Easy
                or ManiaModId.NoFail
                or ManiaModId.DifficultyAdjust
                or ManiaModId.WindUp
                or ManiaModId.WindDown
                or ManiaModId.AdaptiveSpeed => 0.5,
            ManiaModId.HalfTime
                or ManiaModId.Daycore =>
                rateAdjustScoreMultiplier(FixedRateSpeedChange),
            ManiaModId.NoRelease
                or ManiaModId.ConstantSpeed
                or ManiaModId.HoldOff
                or >= ManiaModId.Key1 and <= ManiaModId.Key10 => 0.9,
            _ => 1,
        };

    private static double rateAdjustScoreMultiplier(double speedChange)
    {
        double value = (int)(speedChange * 10) / 10.0;
        value -= 1;
        // Below the old 0.5x limit, keep the minimum award instead of going negative.
        return speedChange >= 1
            ? 1 + value / 5
            : Math.Max(.1, 0.6 + value);
    }

    public string Fingerprint => ManiaModText.Fingerprint(this);

    public IReadOnlyList<string> Acronyms =>
        mods.Select(static mod =>
                OsuManiaModParityCatalog.Get(mod).Acronym)
            .ToArray();

    public IReadOnlyList<string> DisplayLabels => ManiaModText.DisplayLabels(this);

    public bool Contains(ManiaModId mod) => Array.IndexOf(mods, mod) >= 0;

    public ManiaModSet With(ManiaModId mod, bool enabled)
    {
        // Retain only the settings for active, compatible Mods. Newly enabled
        // rate Mods start at their own defaults, including the pitch switch.
        var entries = ManiaModConfigurationCodec.Capture(this).Mods
            .Where(e =>
            {
                var current = OsuManiaModParityCatalog.ByKey(e.Key).Id;
                return enabled ? !ManiaModCompatibility.Conflicts(current, mod) : current != mod;
            }).ToList();
        if (enabled && !Contains(mod))
            entries.Add(new(OsuManiaModParityCatalog.Get(mod).Key));
        return ManiaModConfigurationCodec.Restore(new(ManiaModConfigurationEnvelope.CurrentSchemaVersion, entries));
    }

    public bool Equals(ManiaModSet? other) =>
        ReferenceEquals(this, other)
        || other != null
        && mods.SequenceEqual(other.mods)
        && RandomSeed == other.RandomSeed
        && CoverCoverage.Equals(other.CoverCoverage)
        && CoverDirection == other.CoverDirection
        && FlashlightSizeMultiplier.Equals(
            other.FlashlightSizeMultiplier)
        && FlashlightComboBasedSize
           == other.FlashlightComboBasedSize
        && AccuracyChallengeMinimum.Equals(
            other.AccuracyChallengeMinimum)
        && AccuracyChallengeMode == other.AccuracyChallengeMode
        && PerfectRequirePerfectHits
           == other.PerfectRequirePerfectHits
        && DifficultyAdjustDrainRate
           == other.DifficultyAdjustDrainRate
        && DifficultyAdjustOverallDifficulty
           == other.DifficultyAdjustOverallDifficulty
        && DifficultyAdjustExtendedLimits
           == other.DifficultyAdjustExtendedLimits
        && MutedInverse == other.MutedInverse
        && MutedMetronome == other.MutedMetronome
        && MutedComboCount == other.MutedComboCount
        && MutedAffectsHitSounds == other.MutedAffectsHitSounds
        && TimeRampInitialRate.Equals(other.TimeRampInitialRate)
        && TimeRampFinalRate.Equals(other.TimeRampFinalRate)
        && TimeRampAdjustPitch == other.TimeRampAdjustPitch
        && AdaptiveInitialRate.Equals(other.AdaptiveInitialRate)
        && AdaptiveAdjustPitch == other.AdaptiveAdjustPitch
        && FixedRateSpeedChange.Equals(other.FixedRateSpeedChange)
        && FixedRateAdjustPitch == other.FixedRateAdjustPitch
        && NoPauseAllowedPauses == other.NoPauseAllowedPauses;

    public override bool Equals(object? obj) =>
        obj is ManiaModSet other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (ManiaModId mod in mods)
            hash.Add(mod);
        hash.Add(RandomSeed);
        hash.Add(CoverCoverage);
        hash.Add(CoverDirection);
        hash.Add(FlashlightSizeMultiplier);
        hash.Add(FlashlightComboBasedSize);
        hash.Add(AccuracyChallengeMinimum);
        hash.Add(AccuracyChallengeMode);
        hash.Add(PerfectRequirePerfectHits);
        hash.Add(DifficultyAdjustDrainRate);
        hash.Add(DifficultyAdjustOverallDifficulty);
        hash.Add(DifficultyAdjustExtendedLimits);
        hash.Add(MutedInverse);
        hash.Add(MutedMetronome);
        hash.Add(MutedComboCount);
        hash.Add(MutedAffectsHitSounds);
        hash.Add(TimeRampInitialRate);
        hash.Add(TimeRampFinalRate);
        hash.Add(TimeRampAdjustPitch);
        hash.Add(AdaptiveInitialRate);
        hash.Add(AdaptiveAdjustPitch);
        hash.Add(FixedRateSpeedChange);
        hash.Add(FixedRateAdjustPitch);
        hash.Add(NoPauseAllowedPauses);

        return hash.ToHashCode();
    }

    private static void validateDifficultyAdjustValue(
        double? value,
        double minimum,
        double maximum,
        string parameterName)
    {
        if (value is not double actual)
            return;

        if (!double.IsFinite(actual)
            || actual < minimum
            || actual > maximum)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                Issue.With("issue.mods.adjust_range", $"{minimum}", $"{maximum}"));
        }
    }

    private static bool isSlowRateMod(ManiaModId mod) =>
        mod is ManiaModId.HalfTime or ManiaModId.Daycore;

    internal static double DefaultFixedRateFor(ManiaModId mod) =>
        isSlowRateMod(mod) ? 0.75 : 1.5;
}
