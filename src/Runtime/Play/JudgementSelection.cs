using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Captured before loading the chart. Re-match against the actual file at launch.
public readonly record struct JudgementRequest(JudgeStyle Style, int? PresetOd, bool JudgeTails, bool MinesEnabled)
{
    public JudgementProfile Resolve(JudgementSource source, ManiaModSet? mods)
    {
        var profile = PresetOd is int od && JudgementProfile.FamilyOf(Style) == JudgeFamily.Osu
            ? new JudgementProfile(Style, od)
            : JudgementConversion.Match(Style, PresetOd is int pinned ? new(pinned / 10d) : source.Effective(mods));
        return profile with { JudgeTails = profile.SupportsTailToggle && JudgeTails, MinesEnabled = MinesEnabled };
    }
}

public sealed class JudgementSelection
{
    private sealed record Preferences(int Version, [property: JsonRequired] JudgeStyle Selected, JudgeStyle[] Variants,
        [property: JsonRequired] bool JudgeTails, [property: JsonRequired] bool MinesEnabled, int?[] PresetOd);

    private static readonly JsonSerializerOptions json = new()
    {
        Converters = { new JsonStringEnumConverter<JudgeStyle>() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private static readonly JudgeStyle[] styles = Enum.GetValues<JudgeStyle>();
    private static readonly JudgeStyle[] defaults = Enum.GetValues<JudgeFamily>()
        .Select(f => f == JudgeFamily.Osu ? JudgeStyle.OsuLazer : styles.First(s => JudgementProfile.FamilyOf(s) == f)).ToArray();
    private readonly JudgeStyle[] variants = [.. defaults];
    // The separate speed panel selects a standard preset by reference OD in tenths.
    private readonly int?[] presetOd = new int?[styles.Length];
    private JudgeStyle selected = JudgeStyle.OsuLazer;
    private JudgementSource source;
    private double chartBpm = 120;
    private ManiaModSet mods = ManiaModSet.Empty;
    public bool JudgeTails { get; private set; } = true;
    public bool MinesEnabled { get; private set; } = true;
    public bool MinesAvailable { get; private set; } = true;
    public JudgementRules Preview { get; private set; } = new(JudgementProfile.Preset(JudgeStyle.OsuLazer));
    public JudgementProfile Active => Preview.Profile;
    public JudgementSource Reference => source.Effective(mods);
    public bool Automatic => !presetOd[(int)selected].HasValue;
    public double? DisplayOd => !Active.UsesOd ? null : Active.Family == JudgeFamily.Osu ? Preview.OverallDifficulty
        : presetOd[(int)selected] / 10d ?? Reference.Od;
    public JudgementRequest Request => new(selected, presetOd[(int)selected], JudgeTails, MinesEnabled);

    public void Context(JudgementSource chart, ManiaModSet? current, bool minesAvailable = true, double bpm = 120)
    {
        MinesAvailable = minesAvailable;
        if (source == chart && chartBpm == bpm && ReferenceEquals(mods, current ?? ManiaModSet.Empty)) return;
        chartBpm = bpm;
        source = chart;
        mods = current ?? ManiaModSet.Empty;
        Refresh();
    }

    public void SelectFamily(JudgeFamily family)
    {
        if (Enum.IsDefined(family)) SelectStyle(variants[(int)family]);
    }

    public void SelectStyle(JudgeStyle style)
    {
        if (!Enum.IsDefined(style)) return;
        selected = style;
        variants[(int)JudgementProfile.FamilyOf(style)] = style;
        Refresh();
    }

    public void SetJudgeTails(bool enabled)
    {
        if (!Active.SupportsTailToggle) return;
        JudgeTails = enabled;
        Refresh();
    }

    public void SetMinesEnabled(bool enabled)
    {
        if (!MinesAvailable) return;
        MinesEnabled = enabled;
        Refresh();
    }

    public bool SetOd(int? tenths)
    {
        if (!Active.UsesOd || tenths is < 0 or > 100) return false;
        presetOd[(int)selected] = tenths;
        Refresh();
        return true;
    }

    private void Refresh() => Preview = new(Request.Resolve(source, mods), source.Od ?? 5, mods, previewBpm: chartBpm);

    public string Save() => JsonSerializer.Serialize(new Preferences(2, selected, variants,
        JudgeTails, MinesEnabled, presetOd), json);

    public bool Load(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 131072) return false;
        try
        {
            using var doc = JsonDocument.Parse(value);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Version", out var version) ||
                version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int revision)) return false;
            Preferences? p;
            if (revision == 1)
            {
                // Keep the game and version choices. Never carry editor windows, release
                // scaling or pinned levels from the retired editor into a new round.
                if (!root.TryGetProperty("Selected", out var style) || !root.TryGetProperty("Variants", out var list) ||
                    list.Deserialize<JudgeStyle[]>(json) is not { } saved) return false;
                p = new(2, style.Deserialize<JudgeStyle>(json), saved, true, true, new int?[styles.Length]);
            }
            else p = root.Deserialize<Preferences>(json);
            if (p is not { Version: 2, Variants: not null, PresetOd: not null } || !Enum.IsDefined(p.Selected)) return false;
            // Accept the two released preference shapes without changing saved enum ordinals.
            int priorStyles = p.Variants.Length switch
            {
                (int)JudgeFamily.Ez2Ac => (int)JudgeStyle.Ez2Ac,
                (int)JudgeFamily.O2Jam => (int)JudgeStyle.O2Jam,
                _ => styles.Length
            };
            if (p.Variants.Length > variants.Length || (int)p.Selected >= priorStyles ||
                (revision != 1 && p.PresetOd.Length != priorStyles)) return false;
            if (priorStyles < styles.Length)
                p = p with { Variants = [.. p.Variants, .. defaults[p.Variants.Length..]],
                    PresetOd = [.. p.PresetOd, .. new int?[styles.Length - p.PresetOd.Length]] };
            if (p.Variants.Length != variants.Length || p.PresetOd.Length != styles.Length ||
                p.PresetOd.Skip((int)JudgeStyle.Ez2Ac).Any(od => od.HasValue) ||
                p.PresetOd.Any(od => od is < 0 or > 100)) return false;
            for (int i = 0; i < variants.Length; i++)
                if (!Enum.IsDefined(p.Variants[i]) || (int)JudgementProfile.FamilyOf(p.Variants[i]) != i) return false;
            if (p.Variants[(int)JudgementProfile.FamilyOf(p.Selected)] != p.Selected) return false;

            selected = p.Selected;
            p.Variants.CopyTo(variants, 0);
            p.PresetOd.CopyTo(presetOd, 0);
            JudgeTails = p.JudgeTails;
            MinesEnabled = p.MinesEnabled;
            Refresh();
            return true;
        }
        catch (JsonException) { return false; }
    }
}
