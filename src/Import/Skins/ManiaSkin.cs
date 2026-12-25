using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class ManiaSkin(SkinSource source, IniSection general, IniSection fonts, IniSection colors,
    bool preferStandard, string presetFolder)
{
    private static readonly string[] standard = [".png", "@2x.png", ".jpg", "@2x.jpg", ".jpeg", ".webp"];
    private static readonly string[] retina = ["@2x.png", ".png", "@2x.jpg", ".jpg", ".jpeg", ".webp"];
    private readonly Dictionary<string, Sprite?> cache = new(StringComparer.OrdinalIgnoreCase);

    public static SkinDefinition Read(SkinSource source, string label, bool preferStandard, string ini)
    {
        var text = source.Text(ini);
        var sections = IniSection.Parse(text);
        string file = Path.GetFileName(ini).ToLowerInvariant();
        if (file != "skin.ini" && !sections.Any(s => s.Name == "mania"))
        {
            if (file is not ("4k.ini" or "7k.ini") ||
                !sections[0].Keys.Any(k => k.StartsWith("NoteImage", StringComparison.OrdinalIgnoreCase)
                    || k.Equals("ColumnWidth", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("所选配置没有可用的 Mania 轨道。");
            // Standalone key-count snippets replace only the lane layout. Preserve
            // the parent skin's fonts, colours and general settings, never its key binds.
            sections = IniSection.Parse(source.Text("skin.ini"));
            sections.RemoveAll(s => s.Name == "mania");
            sections.Add(IniSection.Parse($"[Mania]\nKeys: {file[0]}\n{text}")[1]);
        }
        var general = sections.FirstOrDefault(s => s.Name == "general") ?? new IniSection("");
        IniSection Section(string name) => sections.FirstOrDefault(s => s.Name == name) ?? new(name);
        var skin = new ManiaSkin(source, general, Section("fonts"), Section("colours"), preferStandard,
            ini[..(ini.LastIndexOf('/') + 1)]);
        var mania = sections.Where(s => s.Name == "mania").ToArray();
        // Replacement INIs may still reference deleted variants. Only borrow missing
        // sprites from the same key count in this skin's main configuration.
        var parent = !ini.Equals("skin.ini", StringComparison.OrdinalIgnoreCase)
            ? IniSection.Parse(source.Text("skin.ini")).Where(s => s.Name == "mania").ToArray() : [];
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
        }
        // An osu! skin without a Mania section can still provide an entire interface.
        // Never invent a second key count for a skin with a dedicated layout.
        if (mania.Length == 0 && modes.Count == 0 && common is { Menus: { } menus, Hud: { } hud }
            && source.Has("skin.ini") && menus.Selection().Concat(menus.Round()).Concat(hud.Sprites()).Any(s => s != null))
        {
            foreach (int keys in new[] { 4, 7 })
                modes.Add(SkinMode.Default(keys) with
                {
                    Hud = hud, Menus = menus, InterfaceOnly = true, LayeredSounds = common.LayeredSounds
                });
        }
        return new(general.Value("Name", label), general.Value("Author"), "osu!mania", modes.ToArray());
    }

    private Sprite? SpriteFor(string key, bool flip = false, bool single = false)
    {
        key = key.Replace('\\', '/').Trim('"');
        if (key.StartsWith("./")) key = key[2..];
        if (Path.GetExtension(key).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp")
            key = key[..key.LastIndexOf('.')];
        string cacheKey = single ? "static:" + key : key;
        if (!cache.TryGetValue(cacheKey, out var sprite))
        {
            bool hd = false, firstHd = false;
            int? Find(string stem)
            {
                foreach (string suffix in single || preferStandard ? standard : retina)
                    if (source.Has(stem + suffix))
                    {
                        hd = suffix.StartsWith('@') || stem.EndsWith("@2x", StringComparison.OrdinalIgnoreCase);
                        return source.Asset(stem + suffix);
                    }
                return null;
            }
            var frames = new List<int>();
            for (int i = 0; i < (single ? 1 : 256) && Find($"{key}-{i}") is int id; i++)
            {
                if (i == 0) firstHd = hd;
                frames.Add(id);
            }
            if (frames.Count > 0) hd = firstHd;
            if (frames.Count == 0 && Find(key) is int staticFrame) frames.Add(staticFrame);
            float fps = general.Number("AnimationFramerate", 0, 0, 1000);
            sprite = frames.Count == 0 ? null : new(frames.ToArray(), fps > 0 ? fps : frames.Count, HiDpi: hd);
            cache.Add(cacheKey, sprite);
        }
        return flip && sprite != null ? sprite with { Flip = true } : sprite;
    }

    private Sprite? ColumnImage(string path, int keys, bool flip)
    {
        var exact = SpriteFor(path, flip);
        if (exact != null) return exact;
        path = path.Replace('\\', '/').Trim('"');
        int start = path.LastIndexOf('/') + 1;
        // Presets sometimes ship the images that would be copied alongside skin.ini.
        // Match by filename only in the selected preset, never in arbitrary sibling folders.
        if (presetFolder.Length > start && presetFolder.StartsWith(path[..start], StringComparison.OrdinalIgnoreCase)
            && SpriteFor(presetFolder + path[start..], flip) is { } local) return local;
        string keyFolder = $"{keys}k/";
        return start > keyFolder.Length && path.StartsWith(keyFolder, StringComparison.OrdinalIgnoreCase)
            ? SpriteFor(keyFolder + path[start..], flip) : null;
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
            if (SpriteFor($"{dir}/{fallback}", flip) is { } candidate) return candidate;
        }
        if (fallback.StartsWith("mania-key", StringComparison.Ordinal))
        {
            string prefix = $"{keys}k/keys/";
            string state = fallback.EndsWith('D') ? "D" : "";
            return SpriteFor(prefix + fallback, flip) ?? SpriteFor(prefix + fallback["mania-".Length..], flip)
                ?? SpriteFor(prefix + "key1" + state, flip);
        }
        return null;
    }

    private DigitFont? Font(string type)
    {
        string prefix = fonts.Value(type + "Prefix", "score");
        var glyphs = new Sprite?[DigitFont.Characters.Length];
        for (int i = 0; i < glyphs.Length; i++)
        {
            string suffix = i switch { 10 => "dot", 11 => "percent", 12 => "x", _ => i.ToString() };
            glyphs[i] = SpriteFor($"{prefix}-{suffix}") ?? SpriteFor($"score-{suffix}");
        }
        if (glyphs.Take(10).Any(g => g == null)) return null;
        return new(glyphs, fonts.Number(type + "Overlap", 0, -128, 128));
    }

    private SkinMenus Menus()
    {
        Sprite? Art(string name) => SpriteFor(name, single: true);
        uint? Color(string key) => colors.ContainsKey(key) ? colors.Color(key, 0xffffffff) : null;
        return new(Art("menu-background"), Art("menu-button-background"), Art("menu-back"),
            Art("pause-overlay"), Art("pause-continue"), Art("pause-retry"), Art("pause-back"),
            Art("ranking-panel"), Art("ranking-title"), Art("ranking-retry"),
            Color("SongSelectActiveText"), Color("SongSelectInactiveText"), Art("fail-background"));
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
                idle[i] = SpriteFor(stem, reverse);
                pressed[i] = SpriteFor(stem + "D", reverse) ?? idle[i];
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
                return reverse && s.Flag(name + i + suffix, s.Flag(name + i, s.Flag(name, true)));
            }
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
                if (SpriteFor(prefix + "1H") != null && SpriteFor(prefix + "2H") != null && SpriteFor(prefix + "3H") != null)
                    tap = SpriteFor(prefix + (type == 'S' ? '3' : type) + "H", Flip("Note"));
            }
            head ??= tap;
            // Some replacement folders include a common noteL/noteT pair with the
            // per-column tap sprites, while their ini still refers to a removed set.
            Sprite? Shared(string suffix) => presetFolder.Length > 0 && SpriteFor(presetFolder + note) != null
                ? SpriteFor(presetFolder + "note" + suffix, Flip("Note", suffix)) : null;
            var tail = Part("T") ?? Shared("T") ?? head;
            var body = Part("L") ?? Shared("L");
            if (body == null && source.Has($"{keys}k/notes/{note}.png"))
                body = SpriteFor($"{keys}k/notes/mania-note1L", Flip("Note", "L"));
            var idle = ColumnSprite(s.Value($"KeyImage{i}", key), key, keys, s.Value($"KeyImage{i}D"), Flip("Key"));
            lanes[i] = new(width[i], i == keys - 1 ? 0 : Math.Max(gap[i], 1 - width[i]),
                s.Color($"Colour{i + 1}", 0x000000ff), tap, head, body, tail, idle,
                ColumnSprite(s.Value($"KeyImage{i}D", key + "D"), key + "D", keys,
                    s.Value($"KeyImage{i}"), Flip("Key", "D")) ?? idle,
                Style(s.Value($"NoteBodyStyle{i}"), bodyStyle),
                Flash: SpriteFor(s.Value("LightingN", "lightingN"), reverse),
                Glow: SpriteFor(s.Value("LightingL", "lightingL"), reverse),
                LightColor: s.Color($"ColourLight{i + 1}", 0xffffffff),
                FlashWidth: flash[i], GlowWidth: glow[i]);
        }
        Sprite? Rating(string grade) => SpriteFor(s.Value("Hit" + grade, "mania-hit" + grade))
            ?? SpriteFor("mania-hit" + grade);
        var light = SpriteFor(s.Value("StageLight", "mania-stage-light"), reverse);
        return new(lanes, s.Number("HitPosition", 402, 240), reverse, s.Flag("KeysUnderNotes"),
            s.Number("WidthForNoteHeightScale", width.Min(), 1, 200),
            s.List("ColumnLineWidth", keys + 1, 2, 0, 30), s.Color("ColourColumnLine", 0xffffffff),
            SpriteFor(s.Value("StageHint", "mania-stage-hint")),
            SpriteFor(s.Value("StageLeft", "mania-stage-left")),
            SpriteFor(s.Value("StageRight", "mania-stage-right")),
            SpriteFor(s.Value("StageBottom", "mania-stage-bottom"), reverse),
            s.Flag("JudgementLine"), s.Color("ColourJudgementLine", 0xffffffff),
            Ratings: [Rating("300g"), Rating("300"), Rating("200"), Rating("100"), Rating("50"), Rating("0")],
            ScorePosition: s.Number("ScorePosition", 160),
            StageLight: light == null ? null : light with { Fps = s.Number("LightFramePerSecond", 24, 1, 1000) },
            LightPosition: s.Number("LightPosition", 413),
            ColumnStart: s.ContainsKey("ColumnStart") ? s.Number("ColumnStart", 0, 0, 2048) : null,
            ColumnRight: s.Number("ColumnRight", 0, 0, 2048),
            Hud: new(Font("Score"), Font("Combo"), s.Number("ComboPosition", 111, -480, 960),
                SpriteFor("scorebar-bg"), SpriteFor("scorebar-colour"),
                SpriteFor(s.Value("WarningArrow", "mania-warningarrow"), reverse),
                modern || general.Number("Version", 1) >= 2.4 ? 1 : 1.6f,
                SpriteFor("scorebar-marker") ?? SpriteFor("scorebar-ki"),
                SpriteFor("scorebar-kidanger"), SpriteFor("scorebar-kidanger2"),
                SpriteFor("comboburst-mania", single: true) ?? SpriteFor("comboburst", single: true),
                s.Value("ComboBurstStyle").ToLowerInvariant() switch { "1" or "right" => 1, "2" or "both" => 2, _ => 0 }),
            Covers: Covers(keys, reverse), Menus: Menus(),
            BarHeight: s.Number("BarlineHeight", 1.2f, 0, 32), BarColor: s.Color("ColourBarline", 0xffffff60),
            LayeredSounds: general.Flag("LayeredHitSounds", true));
    }
}
