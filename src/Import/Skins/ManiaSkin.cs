using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class ManiaSkin(SkinSource source, IniSection general, IniSection fonts, IniSection colors, bool preferStandard)
{
    private static readonly string[] standard = [".png", "@2x.png", ".jpg", "@2x.jpg", ".jpeg", ".webp"];
    private static readonly string[] retina = ["@2x.png", ".png", "@2x.jpg", ".jpg", ".jpeg", ".webp"];
    private readonly Dictionary<string, Sprite?> cache = new(StringComparer.OrdinalIgnoreCase);

    public static SkinDefinition Read(SkinSource source, string label, bool preferStandard)
    {
        var sections = IniSection.Parse(source.Text("skin.ini"));
        var general = sections.FirstOrDefault(s => s.Name == "general") ?? new IniSection("");
        IniSection Section(string name) => sections.FirstOrDefault(s => s.Name == name) ?? new(name);
        var skin = new ManiaSkin(source, general, Section("fonts"), Section("colours"), preferStandard);
        var mania = sections.Where(s => s.Name == "mania").ToArray();
        var modes = new List<SkinMode>();
        foreach (int keys in new[] { 4, 7 })
        {
            var section = mania.FirstOrDefault(s => s.Number("Keys", 0) == keys);
            if (section == null && mania.Length > 0) continue;
            var mode = skin.Mode(section ?? new("mania"), keys);
            if (mode.Lanes.Any(l => l.Tap != null || l.Head != null || l.Body != null || l.Key != null)
                || section != null && (mode.Bottom != null || mode.Hint != null || mode.Left != null ||
                    mode.Right != null || section.ContainsKey("ColumnWidth"))) modes.Add(mode);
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

    private Sprite? ColumnSprite(string configured, string fallback, int keys, string related, bool flip)
    {
        // Exact paths win. Only search conventional folders for the missing part, never other key counts.
        var image = SpriteFor(configured, flip);
        if (image != null) return image;
        if (!configured.Equals(fallback, StringComparison.OrdinalIgnoreCase) &&
            SpriteFor(fallback, flip) is { } standard) return standard;
        string folder = related.Replace('\\', '/');
        int slash = folder.LastIndexOf('/');
        string? parent = slash > 0 ? folder[..slash] : null;
        foreach (string? dir in new[] { parent, $"{keys}k/notes", $"Notes{keys}K", $"{keys}k", $"mania/{keys}k", "mania" })
        {
            if (dir == null) continue;
            if (SpriteFor($"{dir}/{fallback}", flip) is { } candidate) return candidate;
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

    private SkinMode Mode(IniSection s, int keys)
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
            Sprite? Part(string suffix) => ColumnSprite(s.Value($"NoteImage{i}{suffix}", note + suffix),
                note + suffix, keys, suffix == "L" ? s.Value($"NoteImage{i}") : bodyPath, Flip("Note", suffix));
            var tap = Part("");
            var head = Part("H") ?? tap;
            var tail = Part("T") ?? head;
            var idle = ColumnSprite(s.Value($"KeyImage{i}", key), key, keys, s.Value($"KeyImage{i}D"), Flip("Key"));
            lanes[i] = new(width[i], i == keys - 1 ? 0 : Math.Max(gap[i], 1 - width[i]),
                s.Color($"Colour{i + 1}", 0x000000ff), tap, head, Part("L"), tail, idle,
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
            Ratings: [Rating("300g") ?? Rating("300"), Rating("300") ?? Rating("200"),
                Rating("100") ?? Rating("50"), Rating("0")],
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
