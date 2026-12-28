using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Mods;
using static YokkoNeko.Core.Mods.ManiaModId;
using Mod = YokkoNeko.Core.Mods.ManiaModId;
using static YokkoNeko.Core.Mods.ManiaModConfigurationCodec;

namespace YokkoNeko.Runtime.Play;

// A zero step represents a switch. All ranges are in the displayed units.
public readonly record struct ModOption(string Name, double Value, double Min, double Max, double Step)
{
    public ModOption(string name, bool on) : this(name, on ? 1 : 0, 0, 1, 0) { }

    // Match the displayed decimal steps even at half steps such as 1.025 / 0.05.
    internal double Snap(double value)
    {
        value = Math.Clamp(value, Min, Max);
        if (Step == 0) return value;
        decimal step = (decimal)Step;
        return (double)(Math.Round((decimal)value / step, MidpointRounding.AwayFromZero) * step);
    }
}

public sealed class ModSelection
{
    private sealed record Preferences(ManiaModConfigurationEnvelope Active, ManiaModConfigurationEntry[] Remembered);
    private static readonly JsonSerializerOptions json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private readonly Dictionary<string, ManiaModConfigurationEntry> remembered = [];
    public ManiaModSet Active { get; private set; } = ManiaModSet.Empty;
    // The footer borrows CS for one difficulty. Preferences, rating filters and
    // course selection still use Active, even when another Mod is edited.
    private int svChart = -1;
    private bool quickNsv;
    public ManiaModSet ForChart(int index) =>
        quickNsv && index == svChart ? Active.With(ConstantSpeed, true) : Active;
    public ManiaModSet Current => ForChart(svChart);
    public bool Nsv => IsNsvFor(svChart);
    public bool IsNsvFor(int index) => index >= 0 && index == svChart && (quickNsv || Active.Contains(ConstantSpeed));

    public bool SelectSvChart(int index)
    {
        if (index == svChart) return false;
        svChart = index;
        bool cleared = quickNsv;
        quickNsv = false;
        return cleared;
    }

    // Return true only when disabling a saved CS also changed the preferences.
    public bool ToggleNsv()
    {
        if (svChart < 0) return false;
        if (Active.Contains(ConstantSpeed))
        {
            Active = Active.With(ConstantSpeed, false);
            return true;
        }
        quickNsv = !quickNsv;
        return false;
    }

    private static bool Persistent(ManiaModId id) => id is not
        (Autoplay or Cinema or Perfect or SuddenDeath or AccuracyChallenge or >= DrillJack and <= DrillHold);
    private static bool Remember(ManiaModId id) => id is
        Perfect or Cover or Flashlight or AccuracyChallenge or DifficultyAdjust or Muted or WindUp or WindDown or AdaptiveSpeed or NoPause;

    // Explicit presets include session-only challenges, drills and random seeds.
    public static string Preset(ManiaModConfigurationEnvelope data) => JsonSerializer.Serialize(data, json);
    public string CapturePreset() => Preset(Capture(Current));

    public bool ApplyPreset(string value)
    {
        try
        {
            if (JsonSerializer.Deserialize<ManiaModConfigurationEnvelope>(value, json) is not { } data) return false;
            var next = Restore(data);
            foreach (var entry in data.Mods) Id(entry.Key);
            foreach (var entry in data.Mods)
                if (Remember(Id(entry.Key))) remembered[entry.Key] = entry;
            Active = next;
            quickNsv = false;
            return true;
        }
        catch (Exception e) when (e is InvalidDataException or JsonException or NotSupportedException
            or ArgumentException or InvalidOperationException or OverflowException) { return false; }
    }

    public string Save()
    {
        var all = Capture(Active);
        return JsonSerializer.Serialize(new Preferences(all with
        {
            Mods = all.Mods.Where(e => Persistent(Id(e.Key))).ToArray()
        }, remembered.Values.ToArray()), json);
    }

    private static ManiaModId Id(string key)
    {
        if (!OsuManiaModParityCatalog.TryGet(key, out var mod) || mod == null ||
            !OsuManiaModParityCatalog.NativeMania.Contains(mod) && !OsuManiaModParityCatalog.Drills.Contains(mod))
            throw new InvalidDataException("issue.mods.unsupported");
        return mod.Id;
    }

    public bool Load(string value)
    {
        if (string.IsNullOrEmpty(value)) return true;
        try
        {
            var data = JsonSerializer.Deserialize<Preferences>(value, json);
            if (data?.Active == null || data.Remembered == null) return false;
            var active = Restore(data.Active);
            foreach (var entry in data.Active.Mods)
                if (!Persistent(Id(entry.Key))) return false;
            foreach (var entry in data.Remembered)
            {
                if (entry == null || !Remember(Id(entry.Key))) return false;
                Restore(data.Active with { Mods = [entry] });
            }
            remembered.Clear();
            foreach (var entry in data.Remembered) remembered[entry.Key] = entry;
            Active = active;
            quickNsv = false;
            return true;
        }
        catch (Exception e) when (e is InvalidDataException or JsonException or NotSupportedException) { return false; }
    }

    public void Clear()
    {
        Active = ManiaModSet.Empty;
        quickNsv = false;
    }

    public ModOption PlaybackRate => Active.HasDynamicRate
        ? new("rate", Active.PlaybackRate, .5, 2, .01)
        : new("rate", Active.PlaybackRate, ManiaModSet.MinimumFixedRate, ManiaModSet.MaximumFixedRate, .05);

    // Song-select shortcuts edit the same rate Mod as the full panel.
    public void SetPlaybackRate(double value)
    {
        if (Active.HasDynamicRate || !double.IsFinite(value) || value < PlaybackRate.Min || value > PlaybackRate.Max) return;
        SetFixedRate(PlaybackRate.Snap(value));
    }

    public bool SetTargetBpm(double source, double target)
    {
        if (!double.IsFinite(source) || source <= 0) return false;
        return SetExactRate(target / source);
    }

    public bool SetExactRate(double rate)
    {
        if (Active.HasDynamicRate || rate is not (>= ManiaModSet.MinimumFixedRate and <= ManiaModSet.MaximumFixedRate))
            return false;
        SetFixedRate(rate);
        return true;
    }

    private void SetFixedRate(double value)
    {
        var current = Active.FixedRateMod;
        if (value == 1)
        {
            if (current.HasValue) Active = Active.With(current.Value, false);
            return;
        }
        var target = value < 1 ? current == Daycore ? Daycore : HalfTime
            : current == Nightcore ? Nightcore : DoubleTime;
        if (current != target) Active = Active.With(target, true);
        string key = OsuManiaModParityCatalog.Get(target).Key;
        var entry = Capture(Active).Mods.Single(e => e.Key == key);
        Replace(entry with { Settings = entry.Settings! with { SpeedChange = value } });
    }

    public void Toggle(string key)
    {
        var id = Id(key);
        if (id == ConstantSpeed && quickNsv)
        {
            quickNsv = false;
            return;
        }
        bool enable = !Active.Contains(id);
        Active = Active.With(id, enable);
        if (!enable) return;
        if (id == Mod.Random) Reroll();
        else if (remembered.TryGetValue(key, out var entry)) Replace(entry);
    }

    public void Reroll()
    {
        int seed;
        do seed = System.Random.Shared.Next(int.MinValue, int.MaxValue);
        while (seed == Active.RandomSeed);
        Change("random", "seed", seed);
    }

    private void Replace(ManiaModConfigurationEntry entry)
    {
        var all = Capture(Active);
        Active = Restore(all with { Mods = all.Mods.Select(e => e.Key == entry.Key ? entry : e).ToArray() });
        if (Remember(Id(entry.Key))) remembered[entry.Key] = entry;
    }

    public ModOption[] Options(string key)
    {
        var m = Active;
        var id = Id(key);
        if (!m.Contains(id)) return [];
        var rate = PlaybackRate;
        var speed = id is HalfTime or Daycore ? rate with { Max = 1 - rate.Step } : rate with { Min = 1 + rate.Step };
        bool extended = m.DifficultyAdjustExtendedLimits;
        return id switch
        {
            HalfTime or DoubleTime => [speed, new("pitch", m.FixedRateAdjustPitch)],
            Nightcore or Daycore => [speed],
            Mod.Random => [new("seed", m.RandomSeed!.Value, int.MinValue, int.MaxValue, 1)],
            Cover => [new("coverage", m.CoverCoverage * 100, 20, 80, 1),
                new("reverse", m.CoverDirection == ManiaCoverDirection.AgainstScroll)],
            Flashlight => [new("size", m.FlashlightSizeMultiplier, .5, 3, .05), new("shrink", m.FlashlightComboBasedSize)],
            Perfect => [new("strict", m.PerfectRequirePerfectHits)],
            AccuracyChallenge => [new("minimum", m.AccuracyChallengeMinimum * 100, 60, 99.9, .1),
                new("current", m.AccuracyChallengeMode == ManiaAccuracyMode.Standard)],
            DifficultyAdjust => [new("extended", extended), new("set_hp", m.DifficultyAdjustDrainRate.HasValue),
                new("hp", m.DifficultyAdjustDrainRate ?? 5, 0, extended ? 11 : 10, .1),
                new("set_od", m.DifficultyAdjustOverallDifficulty.HasValue),
                new("od", m.DifficultyAdjustOverallDifficulty ?? 5, extended ? -15 : 0, extended ? 15 : 10, .1)],
            NoPause => [new("pauses", m.NoPauseAllowedPauses, 0, 10, 1)],
            Muted => [new("combo", m.MutedComboCount, m.MutedInverse ? 1 : 0, 500, 1),
                new("inverse", m.MutedInverse), new("click", m.MutedMetronome), new("samples", m.MutedAffectsHitSounds)],
            WindUp or WindDown => [new("start", m.TimeRampInitialRate,
                id == WindUp ? .5 : m.TimeRampFinalRate + .01, id == WindUp ? m.TimeRampFinalRate - .01 : 2, .01),
                new("end", m.TimeRampFinalRate, id == WindUp ? m.TimeRampInitialRate + .01 : .5,
                    id == WindUp ? 2 : m.TimeRampInitialRate - .01, .01), new("pitch", m.TimeRampAdjustPitch)],
            AdaptiveSpeed => [new("start", m.AdaptiveInitialRate, .5, 2, .01), new("pitch", m.AdaptiveAdjustPitch)],
            _ => []
        };
    }

    public void Change(string key, string name, double value)
    {
        var option = Options(key).FirstOrDefault(o => o.Name == name);
        if (option.Name == null || !double.IsFinite(value)) return;
        double v = option.Snap(value);
        bool on = v >= .5;
        var entry = Capture(Active).Mods.Single(e => e.Key == key);
        var s = entry.Settings!;
        double? Limit(double? x) => x.HasValue && !on ? Math.Clamp(x.Value, 0, 10) : x;
        Replace(entry with { Settings = name switch
        {
            "rate" => s with { SpeedChange = v },
            "pitch" => s with { AdjustPitch = on },
            "seed" => s with { Seed = (int)v },
            "coverage" => s with { Coverage = v / 100 },
            "reverse" => s with { Direction = on ? "against-scroll" : "along-scroll" },
            "size" => s with { SizeMultiplier = v },
            "shrink" => s with { ComboBasedSize = on },
            "strict" => s with { RequirePerfectHits = on },
            "minimum" => s with { MinimumAccuracy = Math.Round(v / 100, 3) },
            "current" => s with { AccuracyMode = on ? "standard" : "maximum-achievable" },
            "extended" => s with { ExtendedLimits = on, DrainRate = Limit(s.DrainRate), OverallDifficulty = Limit(s.OverallDifficulty) },
            "set_hp" => s with { DrainRate = on ? s.DrainRate ?? 5 : null },
            "set_od" => s with { OverallDifficulty = on ? s.OverallDifficulty ?? 5 : null },
            "hp" => s with { DrainRate = v },
            "od" => s with { OverallDifficulty = v },
            "pauses" => s with { AllowedPauses = (int)v },
            "combo" => s with { ComboCount = (int)v },
            "inverse" => s with { Inverse = on, ComboCount = Math.Max(on ? 1 : 0, s.ComboCount ?? 100) },
            "click" => s with { Metronome = on },
            "samples" => s with { AffectsHitSounds = on },
            "start" => s with { InitialRate = v },
            "end" => s with { FinalRate = v },
            _ => s
        }});
    }
}
