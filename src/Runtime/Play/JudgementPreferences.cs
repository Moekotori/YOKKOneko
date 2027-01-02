using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

internal sealed class JudgementChoices
{
    internal static readonly JudgeStyle[] Styles = Enum.GetValues<JudgeStyle>();
    internal static readonly JudgeStyle[] Defaults = Enum.GetValues<JudgeFamily>()
        .Select(f => f == JudgeFamily.Osu ? JudgeStyle.OsuLazer : Styles.First(s => JudgementProfile.FamilyOf(s) == f)).ToArray();

    [JsonRequired] public JudgeStyle Selected { get; set; } = JudgeStyle.OsuLazer;
    [JsonRequired] public JudgeStyle[] Variants { get; set; } = [.. Defaults];
    [JsonRequired] public int?[] PresetOd { get; set; } = new int?[Styles.Length];
    public int?[] NativeLevel { get; set; } = new int?[Styles.Length];
    // Ignore retired per-window drafts without losing the selected game and switches.
    [JsonIgnore] public JsonElement Windows { get; init; }
    [JsonRequired] public bool FollowBmsKeys { get; set; } = true;

    [JsonIgnore] public JudgementPreset Preset => new(Selected, PresetOd[(int)Selected],
        FollowBmsKeys && JudgementProfile.FamilyOf(Selected) == JudgeFamily.Bms, NativeLevel[(int)Selected]);

    public bool UpgradeAndValidate()
    {
        // Version 3 before StepMania stored dense arrays indexed by family and style.
        if (Variants?.Length == (int)JudgeFamily.StepMania && PresetOd?.Length == (int)JudgeStyle.StepMania &&
            (NativeLevel?.Length == (int)JudgeStyle.StepMania || NativeLevel?.Length == Styles.Length) &&
            (int)Selected < (int)JudgeStyle.StepMania)
        {
            Variants = [.. Variants, JudgeStyle.StepMania];
            PresetOd = [.. PresetOd, null];
            if (NativeLevel.Length < Styles.Length) NativeLevel = [.. NativeLevel, null];
        }
        if (!Enum.IsDefined(Selected) || Variants?.Length != Defaults.Length || PresetOd?.Length != Styles.Length ||
            NativeLevel?.Length != Styles.Length)
            return false;
        for (int i = 0; i < Styles.Length; i++)
        {
            var preset = JudgementProfile.Preset(Styles[i]);
            if (PresetOd[i] is int od && (od is < 0 or > 100 || !preset.UsesOd)) return false;
            if (NativeLevel[i] is int level &&
                (PresetOd[i].HasValue || !JudgementConversion.Levels(preset.Family).Contains(level))) return false;
        }
        for (int i = 0; i < Variants.Length; i++)
            if (!Enum.IsDefined(Variants[i]) || (int)JudgementProfile.FamilyOf(Variants[i]) != i) return false;
        return Variants[(int)JudgementProfile.FamilyOf(Selected)] == Selected &&
            (!FollowBmsKeys || Variants[(int)JudgeFamily.Bms] == JudgeStyle.Bms7);
    }
}

internal sealed record JudgementPreferences(int Version, JudgementChoices Regular, JudgementChoices Bms,
    [property: JsonRequired] bool JudgeTails, [property: JsonRequired] bool MinesEnabled, JudgementChoices? O2Jam = null)
{
    public ImmutableDictionary<JudgeFamily, bool> NoPause { get; init; } = ImmutableDictionary<JudgeFamily, bool>.Empty;
    // Earlier builds exposed this switch only for Etterna.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? EtternaNoPause { get; init; }

    private sealed record Legacy(int Version, [property: JsonRequired] JudgeStyle Selected, JudgeStyle[] Variants,
        [property: JsonRequired] bool JudgeTails, [property: JsonRequired] bool MinesEnabled, int?[] PresetOd,
        bool? FollowBmsKeys = null);

    private static readonly JsonSerializerOptions json = new()
    {
        Converters = { new JsonStringEnumConverter<JudgeStyle>(), new JsonStringEnumConverter<JudgeFamily>() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public string Save() => JsonSerializer.Serialize(this, json);

    public static JudgementPreferences? Read(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 131072) return null;
        try
        {
            using var doc = JsonDocument.Parse(value);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Version", out var version) ||
                version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int revision)) return null;
            var saved = revision == 3 ? root.Deserialize<JudgementPreferences>(json) : Upgrade(root, revision);
            return saved is { Version: 3, Regular: not null, Bms: not null } &&
                saved.NoPause != null && saved.NoPause.Keys.All(Enum.IsDefined) &&
                saved.Regular.UpgradeAndValidate() && saved.Bms.UpgradeAndValidate() &&
                saved.O2Jam?.UpgradeAndValidate() != false ? saved : null;
        }
        catch (JsonException) { return null; }
    }

    private static JudgementPreferences? Upgrade(JsonElement root, int revision)
    {
        var styles = JudgementChoices.Styles;
        var defaults = JudgementChoices.Defaults;
        Legacy? p;
        if (revision == 1)
        {
            // Keep the game and version choices. Never carry editor windows, release
            // scaling or pinned levels from the retired editor into a new round.
            if (!root.TryGetProperty("Selected", out var style) || !root.TryGetProperty("Variants", out var list) ||
                list.Deserialize<JudgeStyle[]>(json) is not { } saved) return null;
            p = new(2, style.Deserialize<JudgeStyle>(json), saved, true, true, new int?[styles.Length]);
        }
        else p = root.Deserialize<Legacy>(json);
        if (p is not { Version: 2, Variants: not null, PresetOd: not null } || !Enum.IsDefined(p.Selected)) return null;
        // ScoreV2 appended one style to the existing osu! family.
        int priorStyles = p.Variants.Length switch
        {
            (int)JudgeFamily.Ez2Ac => (int)JudgeStyle.Ez2Ac,
            (int)JudgeFamily.O2Jam => (int)JudgeStyle.O2Jam,
            _ when revision == 2 && p.PresetOd.Length == (int)JudgeStyle.OsuScoreV2 => (int)JudgeStyle.OsuScoreV2,
            (int)JudgeFamily.StepMania => (int)JudgeStyle.StepMania,
            _ => styles.Length
        };
        if (p.Variants.Length > defaults.Length || (int)p.Selected >= priorStyles ||
            (revision != 1 && p.PresetOd.Length != priorStyles)) return null;
        if (priorStyles < styles.Length)
            p = p with { Variants = [.. p.Variants, .. defaults[p.Variants.Length..]],
                PresetOd = [.. p.PresetOd, .. new int?[styles.Length - p.PresetOd.Length]] };
        if (p.Variants.Length != defaults.Length) return null;
        var regular = new JudgementChoices
        {
            Selected = p.Selected, Variants = p.Variants, PresetOd = p.PresetOd,
            FollowBmsKeys = p.FollowBmsKeys ?? (p.Variants[(int)JudgeFamily.Bms] == JudgeStyle.Bms7 &&
                JudgementProfile.FamilyOf(p.Selected) != JudgeFamily.Bms)
        };
        return new(3, regular, new() { Selected = JudgeStyle.Bms7 }, p.JudgeTails, p.MinesEnabled);
    }
}
