using System.Text.Json;
using System.Text.Json.Serialization;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// Captured on the UI thread. The final file's OD can differ from a cached catalogue row.
public readonly record struct JudgementRequest(JudgementProfile Manual, bool Automatic)
{
    public JudgementProfile Resolve(JudgementSource source, ManiaModSet? mods) => Automatic
        ? JudgementConversion.Match(Manual.Style, source.Effective(mods)) : Manual;
}

// Remember the last variant of each family, and edits separately for every difficulty.
public sealed class JudgementSelection
{
    private sealed record Preferences(int Version, JudgeStyle Selected, JudgeStyle[] Variants, int?[] Levels,
        JudgementProfile[] Edits, bool[] Automatic,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int?[]? MatchedOd = null);

    private static readonly JsonSerializerOptions json = new()
    {
        Converters = { new JsonStringEnumConverter<JudgeStyle>() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private static readonly JudgeStyle[] styles = Enum.GetValues<JudgeStyle>();
    private static readonly JudgeStyle[] defaults = Enum.GetValues<JudgeFamily>()
        .Select(f => styles.First(s => JudgementProfile.FamilyOf(s) == f)).ToArray();
    private readonly JudgeStyle[] variants = [.. defaults];
    private readonly bool[] automatic = Enumerable.Repeat(true, styles.Length).ToArray();
    // Null distinguishes a first visit from a player explicitly pinning the native default.
    private readonly int?[] levels = new int?[styles.Length];
    // Non-osu styles can be pinned by a reference OD instead of a native level.
    // Keep the reference in tenths: several distinct ODs can match the same preset.
    private readonly int?[] matchedOd = new int?[styles.Length];
    private readonly Dictionary<(JudgeStyle, int), JudgementProfile> edits = [];
    private JudgeStyle selected;
    private JudgementSource source;
    private ManiaModSet mods = ManiaModSet.Empty;
    public JudgementRules Preview { get; private set; } = new(JudgementProfile.Default);
    public JudgementProfile Active => Preview.Profile;
    public JudgementSource Reference => source.Effective(mods);
    public JudgementProfile Suggested { get; private set; } = JudgementProfile.Default;
    public bool Automatic => automatic[(int)selected];
    public bool MatchedByOd => !Automatic && matchedOd[(int)selected].HasValue;
    public double? DisplayOd => MatchedByOd ? matchedOd[(int)selected] / 10d
        : Active.Family == JudgeFamily.Osu ? Preview.OverallDifficulty
        : Automatic ? Reference.Od : null;
    public JudgementRequest Request => new(Active, Automatic);
    public bool CanReset => selected != JudgeStyle.Neko || edits.Count != 0 ||
        !variants.AsSpan().SequenceEqual(defaults) || levels.Any(level => level.HasValue) ||
        matchedOd.Any(od => od.HasValue) || automatic.Contains(false);

    public void Context(JudgementSource chart, ManiaModSet? current)
    {
        if (source == chart && ReferenceEquals(mods, current ?? ManiaModSet.Empty)) return;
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

    public bool SetLevel(int level)
    {
        if (!new JudgementProfile(selected, level).IsValid()) return false;
        if (level == -1)
        {
            SetAutomatic(true);
            return true;
        }
        Pin(level);
        Refresh();
        return true;
    }

    public bool SetOd(int tenths)
    {
        if (tenths is < 0 or > 100) return false;
        if (Active.Family == JudgeFamily.Osu) return SetLevel(tenths);
        Pin(null, tenths);
        Refresh();
        return true;
    }

    private void Pin(int? level, int? od = null)
    {
        int index = (int)selected;
        automatic[index] = false;
        levels[index] = level;
        matchedOd[index] = od;
    }

    public void SetAutomatic(bool enabled)
    {
        if (enabled == Automatic) return;
        int index = (int)selected;
        if (!enabled && !levels[index].HasValue && !matchedOd[index].HasValue)
        {
            // On the first switch to manual keep the matched difficulty under the pointer.
            Edit(Pinned());
            return;
        }
        automatic[index] = enabled;
        Refresh();
    }

    public bool SetRelease(int percent) => Edit(Pinned() with { ReleasePercent = percent });

    public int WidthPercent => JudgementConversion.Width(Active);

    public bool SetWidth(int percent)
    {
        if (Active.Family is not (JudgeFamily.Neko or JudgeFamily.Quaver) || percent is < 50 or > 200)
            return false;
        return Edit(JudgementConversion.WithWidth(Active, percent));
    }

    public bool SetWindow(int index, bool late, double ms, bool linked)
    {
        if ((uint)index >= Active.GradeCount || !double.IsFinite(ms)) return false;
        var windows = Preview.BaseWindows;
        var before = windows[index];
        if (late && before.Late == 0) return false;
        ms = Math.Round(ms, 4);
        var after = new HitWindow(!late || linked ? ms : before.Early,
            (late || linked) && before.Late > 0 ? ms : before.Late);
        if (before == after) return true;
        var pinned = Pinned();
        var changed = windows.With(index, after);
        var preset = new JudgementRules(pinned with { Custom = null }).BaseWindows;
        return Edit(pinned with { Custom = changed == preset ? null : changed });
    }

    private JudgementProfile Pinned() => Active.Level < 0
        ? Active with { Level = Math.Clamp((int)Math.Round(Preview.OverallDifficulty * 10), 0, 100) }
        : Active;

    private bool Edit(JudgementProfile profile)
    {
        if (!profile.IsValid()) return false;
        Pin(profile.Level);
        if (profile.Edited) edits[(selected, profile.Level)] = profile;
        else edits.Remove((selected, profile.Level));
        Refresh();
        return true;
    }

    public void ResetCurrent()
    {
        if (Automatic || MatchedByOd) return;
        edits.Remove((selected, Active.Level));
        Refresh();
    }

    public void ResetAll()
    {
        edits.Clear();
        selected = JudgeStyle.Neko;
        defaults.CopyTo(variants, 0);
        Array.Clear(levels);
        Array.Clear(matchedOd);
        Array.Fill(automatic, true);
        Refresh();
    }

    private void Refresh()
    {
        Suggested = JudgementConversion.Match(selected, Reference);
        var profile = Suggested;
        if (MatchedByOd)
            profile = JudgementConversion.Match(selected, new(matchedOd[(int)selected] / 10d));
        else if (!Automatic)
        {
            int level = levels[(int)selected] ?? JudgementProfile.Preset(selected).Level;
            profile = edits.TryGetValue((selected, level), out var edit) ? edit : new(selected, level);
        }
        Preview = new(profile, source.Od ?? 5, mods);
    }

    public string Save() => JsonSerializer.Serialize(new Preferences(1, selected, variants, levels,
        edits.Values.OrderBy(p => p.Style).ThenBy(p => p.Level).ToArray(), automatic,
        matchedOd.Any(od => od.HasValue) ? matchedOd : null), json);

    public bool Load(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 131072) return false;
        try
        {
            var p = JsonSerializer.Deserialize<Preferences>(value, json);
            if (p is not { Version: 1, Variants: not null, Levels: not null, Edits: not null } ||
                !Enum.IsDefined(p.Selected) || p.Levels.Length != levels.Length ||
                p.Variants.Length != variants.Length || p.Edits.Length > 256 ||
                p.Automatic == null || p.Automatic.Length != automatic.Length ||
                p.MatchedOd != null && p.MatchedOd.Length != styles.Length) return false;
            for (int i = 0; i < variants.Length; i++)
                if (!Enum.IsDefined(p.Variants[i]) || (int)JudgementProfile.FamilyOf(p.Variants[i]) != i) return false;
            if (p.Variants[(int)JudgementProfile.FamilyOf(p.Selected)] != p.Selected) return false;
            var unique = new HashSet<(JudgeStyle, int)>();
            foreach (var edit in p.Edits)
                if (edit == null || edit.Level < 0 || !edit.IsValid() || !edit.Edited ||
                    !unique.Add((edit.Style, edit.Level))) return false;

            // The earliest v1 editor prefilled every level, including -1 for chart OD.
            bool prefilled = p.Levels.Contains(-1) && p.Levels.All(level => level.HasValue);
            foreach (var style in styles)
            {
                int i = (int)style;
                if (p.MatchedOd?[i] is int od)
                {
                    if (od is < 0 or > 100 || p.Levels[i].HasValue ||
                        JudgementProfile.FamilyOf(style) == JudgeFamily.Osu) return false;
                    continue;
                }
                if (p.Levels[i] is int level)
                {
                    if (!new JudgementProfile(style, level).IsValid() || level < 0 && !p.Automatic[i]) return false;
                    bool unusedPreset = prefilled && (p.Automatic[i] || style == JudgeStyle.Neko) &&
                        level == JudgementProfile.Preset(style).Level && !unique.Contains((style, level));
                    if (level == -1 || unusedPreset) p.Levels[i] = null;
                }
                // Only untouched Neko used to start with conversion off. Manual pins include level 0.
                if (style == JudgeStyle.Neko && p.Levels[i] == null)
                {
                    if (unique.Contains((style, 0))) p.Levels[i] = 0;
                    else p.Automatic[i] = true;
                }
                if (!p.Automatic[i] && p.Levels[i] == null) return false;
            }

            selected = p.Selected;
            p.Variants.CopyTo(variants, 0);
            p.Levels.CopyTo(levels, 0);
            if (p.MatchedOd == null) Array.Clear(matchedOd);
            else p.MatchedOd.CopyTo(matchedOd, 0);
            p.Automatic.CopyTo(automatic, 0);
            edits.Clear();
            foreach (var edit in p.Edits) edits.Add((edit.Style, edit.Level), edit);
            Refresh();
            return true;
        }
        catch (JsonException) { return false; }
    }
}
