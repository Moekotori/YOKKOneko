using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class ManiaSkin(SkinSource source, IniSection general, ManiaArt art,
    ManiaInterface counters, string presetFolder)
{
    public static SkinDefinition Read(SkinSource source, string label, bool preferStandard, string ini,
        string text, List<IniSection> sections)
    {
        var main = !ini.Equals("skin.ini", StringComparison.OrdinalIgnoreCase)
            ? IniSection.Parse(source.Text("skin.ini")) : [];
        string file = Path.GetFileName(ini).ToLowerInvariant();
        if (file != "skin.ini" && !sections.Any(s => s.Name == "mania"))
        {
            if (file is not ("4k.ini" or "7k.ini") ||
                !sections[0].Keys.Any(k => k.StartsWith("NoteImage", StringComparison.OrdinalIgnoreCase)
                    || k.Equals("ColumnWidth", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("issue.skin.mania");
            // Standalone key-count snippets replace only the lane layout. Preserve
            // the parent skin's fonts and general settings, never its key binds.
            sections = [IniSection.Parse($"[Mania]\nKeys: {file[0]}\n{text}")[1]];
        }
        IniSection Section(string name)
        {
            var result = new IniSection(name);
            foreach (var section in main.Concat(sections).Where(s => s.Name == name))
                foreach (var entry in section) result[entry.Key] = entry.Value;
            return result;
        }
        var general = Section("general");
        string folder = ini[..(ini.LastIndexOf('/') + 1)];
        var art = new ManiaArt(source, general, preferStandard, folder);
        var skin = new ManiaSkin(source, general, art, new(art, general, Section("fonts")), folder);
        var mania = sections.Where(s => s.Name == "mania").ToArray();
        var parent = main.Where(s => s.Name == "mania").ToArray();
        var modes = new List<SkinMode>();
        SkinMode? common = null;
        foreach (int keys in new[] { 4, 7 })
        {
            var section = mania.FirstOrDefault(s => s.Number("Keys", 0) == keys);
            if (section == null && mania.Length > 0) continue;
            var mode = skin.Mode(section ?? new("mania"), keys, parent.FirstOrDefault(s => s.Number("Keys", 0) == keys));
            common ??= mode;
            if (mode.Lanes.Any(l => l.Tap != null || l.Head != null || l.Body != null || l.Key != null)
                || section != null && (mode.Bottom != null || mode.Hint != null || mode.Left != null ||
                    mode.Right != null || section.ContainsKey("ColumnWidth"))) modes.Add(mode);
            else if (section != null && (mode.Ratings!.Any(r => r != null) || mode.Hud!.Sprites().Any(s => s != null)))
                modes.Add(mode with { InterfaceOnly = true });
        }
        // An osu! skin without a Mania section can still provide a gameplay HUD.
        // Never invent a second key count for a skin with a dedicated layout.
        if (mania.Length == 0 && modes.Count == 0 && common?.Hud is { } hud
            && source.Has("skin.ini") && (hud.Sprites().Any(s => s != null) || common.Ratings!.Any(r => r != null)))
        {
            foreach (int keys in new[] { 4, 7 })
                modes.Add(SkinMode.Default(keys) with
                {
                    Hud = hud, Ratings = common.Ratings, InterfaceOnly = true, LayeredSounds = common.LayeredSounds
                });
        }
        return new(general.Value("Name", label), general.Value("Author"), "osu!mania", modes.ToArray());
    }

    private Sprite? ColumnImage(string path, int keys, bool flip)
    {
        var exact = art.Get(path, flip);
        if (exact != null) return exact;
        path = path.Replace('\\', '/').Trim('"');
        int start = path.LastIndexOf('/') + 1;
        // Presets sometimes ship the images that would be copied alongside skin.ini.
        // Match by filename only in the selected preset, never in arbitrary sibling folders.
        if (presetFolder.Length > start && presetFolder.StartsWith(path[..start], StringComparison.OrdinalIgnoreCase)
            && art.Get(presetFolder + path[start..], flip) is { } local) return local;
        string keyFolder = $"{keys}k/";
        return start > keyFolder.Length && path.StartsWith(keyFolder, StringComparison.OrdinalIgnoreCase)
            ? art.Get(keyFolder + path[start..], flip) : null;
    }

    private Sprite? ColumnSprite(string configured, string fallback, int keys, string related, bool flip)
    {
        // Exact paths win. Only search conventional folders for the missing part, never other key counts.
        var image = ColumnImage(configured, keys, flip);
        if (image != null) return image;
        if (!configured.Equals(fallback, StringComparison.OrdinalIgnoreCase) &&
            ColumnImage(fallback, keys, flip) is { } standard) return standard;
        string folder = related.Replace('\\', '/');
        int slash = folder.LastIndexOf('/');
        string? parent = slash > 0 ? folder[..slash] : null;
        foreach (string? dir in new[] { parent, $"{keys}k/notes", $"Notes{keys}K", $"{keys}k", $"mania/{keys}k", "mania" })
        {
            if (dir == null) continue;
            if (art.Get($"{dir}/{fallback}", flip) is { } candidate) return candidate;
        }
        if (fallback.StartsWith("mania-key", StringComparison.Ordinal))
        {
            string prefix = $"{keys}k/keys/";
            string state = fallback.EndsWith('D') ? "D" : "";
            return art.Get(prefix + fallback, flip) ?? art.Get(prefix + fallback["mania-".Length..], flip)
                ?? art.Get(prefix + "key1" + state, flip);
        }
        return null;
    }

    private LaneCover[] Covers(int keys, bool reverse)
    {
        var covers = new List<LaneCover>();
        var folders = source.Names.Where(p => p.Contains('/')).Select(p => p[..p.LastIndexOf('/')])
            .Where(p => p.Split('/').Any(s => s.ToLowerInvariant() is "lane cover" or "lanecover"
                or "lane covers" or "lane_cover" or "挡板")).Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in folders.Take(32))
        {
            var idle = new Sprite?[keys];
            var pressed = new Sprite?[keys];
            for (int i = 0; i < keys; i++)
            {
                char type = (keys == 4 ? "1221" : "121S121")[i];
                string stem = $"{folder}/mania-key{type}";
                idle[i] = art.Get(stem, reverse);
                pressed[i] = art.Get(stem + "D", reverse) ?? idle[i];
            }
            if (idle.Any(s => s != null)) covers.Add(new(Path.GetFileName(folder), idle, pressed));
        }
        return covers.ToArray();
    }

    private static int Style(string value, int fallback) => value.ToLowerInvariant() switch
    {
        "0" or "stretch" => 0, "1" or "repeat" => 1, "2" or "repeattop" => 2,
        "3" or "repeatbottom" => 3, "4" or "repeattopandbottom" => 4, _ => fallback
    };

    private SkinMode Mode(IniSection s, int keys, IniSection? parent)
    {
        float[] width = s.List("ColumnWidth", keys, 30, 5);
        float[] gap = s.List("ColumnSpacing", keys, 0, -100);
        float[] flash = s.List("LightingNWidth", keys, 0, 0, 500);
        float[] glow = s.List("LightingLWidth", keys, 0, 0, 500);
        bool reverse = s.Flag("UpsideDown");
        bool modern = general.Value("Version").Equals("latest", StringComparison.OrdinalIgnoreCase)
            || general.Number("Version", source.Has("skin.ini") ? 1 : 3) >= 2.5;
        int bodyStyle = Style(s.Value("NoteBodyStyle"), modern ? 3 : 0);
        var lanes = new SkinLane[keys];
        for (int i = 0; i < keys; i++)
        {
            char type = (keys == 4 ? "1221" : "121S121")[i];
            string note = $"mania-note{type}", key = $"mania-key{type}";
            bool Flip(string part, string suffix = "")
            {
                string name = part + "FlipWhenUpsideDown";
                bool enabled = s.Flag(name + i + suffix,
                    s.Flag(name + suffix, s.Flag(name + i, s.Flag(name, true))));
                return (reverse ^ (modern && suffix == "T")) && enabled;
            }
            Sprite? Reuse(Sprite? sprite, string part, string suffix = "") =>
                sprite == null || sprite.Flip == Flip(part, suffix) ? sprite : sprite with { Flip = !sprite.Flip };
            string bodyPath = s.Value($"NoteImage{i}L");
            Sprite? Part(string suffix)
            {
                string field = $"NoteImage{i}{suffix}";
                bool flip = Flip("Note", suffix);
                var image = ColumnSprite(s.Value(field, note + suffix), note + suffix, keys,
                    suffix == "L" ? s.Value($"NoteImage{i}") : bodyPath, flip);
                if (image == null && parent?.Value(field) is { Length: > 0 } original)
                    image = ColumnImage(original, keys, flip);
                return image;
            }
            var tap = Part("");
            var head = Part("H");
            // Some sets put a complete 1/2/3 hold-head palette beside the receptors,
            // while the declared 7K tap names point to files that are no longer there.
            string keyPath = s.Value($"KeyImage{i}").Replace('\\', '/');
            if (tap == null && keys == 7 && keyPath.Contains('/'))
            {
                string prefix = keyPath[..(keyPath.LastIndexOf('/') + 1)] + "mania-note";
                if (art.Get(prefix + "1H") != null && art.Get(prefix + "2H") != null && art.Get(prefix + "3H") != null)
                    tap = art.Get(prefix + (type == 'S' ? '3' : type) + "H", Flip("Note"));
            }
            tap ??= Reuse(head, "Note");
            head ??= Reuse(tap, "Note", "H");
            // Some replacement folders include a common noteL/noteT pair with the
            // per-column tap sprites, while their ini still refers to a removed set.
            Sprite? Shared(string suffix) => presetFolder.Length > 0 && art.Get(presetFolder + note) != null
                ? art.Get(presetFolder + "note" + suffix, Flip("Note", suffix)) : null;
            var tail = Part("T") ?? Shared("T") ?? Reuse(head, "Note", "T");
            var body = Part("L") ?? Shared("L");
            if (body == null && art.Get($"{keys}k/notes/{note}") != null)
                body = art.Get($"{keys}k/notes/mania-note1L", Flip("Note", "L"));
            var idle = ColumnSprite(s.Value($"KeyImage{i}", key), key, keys, s.Value($"KeyImage{i}D"), Flip("Key"));
            lanes[i] = new(width[i], i == keys - 1 ? 0 : Math.Max(gap[i], 1 - width[i]),
                s.Color($"Colour{i + 1}", 0x000000ff), tap, head, body, tail, idle,
                ColumnSprite(s.Value($"KeyImage{i}D", key + "D"), key + "D", keys,
                    s.Value($"KeyImage{i}"), Flip("Key", "D")) ?? Reuse(idle, "Key", "D"),
                Style(s.Value($"NoteBodyStyle{i}"), bodyStyle),
                Flash: art.Named(s, "LightingN", "lightingN", reverse),
                Glow: art.Named(s, "LightingL", "lightingL", reverse),
                LightColor: s.Color($"ColourLight{i + 1}", 0xffffffff),
                FlashWidth: flash[i], GlowWidth: glow[i]);
        }
        Sprite? Rating(string grade) => art.Named(s, "Hit" + grade, "mania-hit" + grade);
        var light = art.Named(s, "StageLight", "mania-stage-light", reverse);
        return new(lanes, s.Number("HitPosition", 402, 240), reverse, s.Flag("KeysUnderNotes"),
            s.Number("WidthForNoteHeightScale", width.Min(), 1, 200),
            s.List("ColumnLineWidth", keys + 1, 2, 0, 30), s.Color("ColourColumnLine", 0xffffffff),
            art.Named(s, "StageHint", "mania-stage-hint", reverse),
            art.Named(s, "StageLeft", "mania-stage-left"),
            art.Named(s, "StageRight", "mania-stage-right"),
            art.Named(s, "StageBottom", "mania-stage-bottom", reverse),
            s.Flag("JudgementLine"), s.Color("ColourJudgementLine", 0xffffffff),
            Ratings: [Rating("300g"), Rating("300"), Rating("200"), Rating("100"), Rating("50"), Rating("0")],
            ScorePosition: s.Number("ScorePosition", 160),
            StageLight: light == null ? null : light with { Fps = s.Number("LightFramePerSecond", 24, 1, 1000) },
            LightPosition: s.Number("LightPosition", 413),
            ColumnStart: s.ContainsKey("ColumnStart") ? s.Number("ColumnStart", 0, 0, 2048) : null,
            ColumnRight: s.Number("ColumnRight", 19, 0, 2048),
            Hud: counters.Read(s, modern, reverse),
            Covers: Covers(keys, reverse),
            BarHeight: s.Number("BarlineHeight", 1.2f, 0, 32), BarColor: s.Color("ColourBarline", 0xffffff60),
            LayeredSounds: general.Flag("LayeredHitSounds", true));
    }
}
