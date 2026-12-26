using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class QuaverSkin(QuaverArt art, IniSection config, int keys)
{
    private const float Unit = 480f / 768;
    private static readonly string[] grades = ["marv", "perf", "great", "good", "okay", "miss"];
    private readonly string folder = $"{keys}k";
    private readonly bool shared = config.Flag("UseFallback");
    private readonly bool sheets = config.Flag("UseHitObjectSheet") || config.Flag("UseAndRotateHitObjectSheet");
    private readonly bool perLane = config.Flag("UsePerLaneSpriteSheets");
    private readonly bool colors = config.Flag("ColorObjectsBySnapDistance");

    public static SkinDefinition Read(SkinSource source, string label, List<IniSection> sections)
    {
        var general = sections.FirstOrDefault(s => s.Name == "general") ?? new("");
        var art = new QuaverArt(source);
        var theme = QuaverMenus.Read(source.Text("skin.yml"), art, out string name, out string author);
        var menus = new SkinMenus(general.Flag("UseSkinBackgrounds") ? art.Background() : null, null, null,
            art.Get("pause/pause-background"), art.Get("pause/pause-continue"), art.Get("pause/pause-retry"),
            art.Get("pause/pause-back"), null, null, null, theme?.RowText, theme?.RowText) { Theme = theme };
        var modes = new List<SkinMode>();
        var interfaces = new List<SkinMode>();
        foreach (int keys in new[] { 4, 7 })
        {
            var section = new IniSection($"{keys}k");
            void Merge(string name)
            {
                foreach (var line in sections.Where(s => s.Name == name).SelectMany(s => s))
                    section[line.Key] = line.Value;
            }
            if (sections.Any(s => s.Name == section.Name && s.Flag("UseFallback"))) Merge("sharedk");
            Merge(section.Name);
            var skin = new QuaverSkin(art, section, keys);
            var lanes = skin.Lanes();
            if (lanes.Any(l => l.Tap != null || l.Head != null || l.Key != null || l.Body != null))
                modes.Add(skin.Mode(lanes, menus));
            else if (theme != null || sections.Any(s => s.Name == section.Name))
            {
                var ui = skin.Mode(lanes, menus);
                if (theme != null || ui.Ratings!.Any(r => r != null) || ui.Hud!.Sprites().Any(p => p != null) ||
                    menus.Selection().Concat(menus.Round()).Any(p => p != null))
                    interfaces.Add(ui with { InterfaceOnly = true });
            }
        }
        if (modes.Count == 0) modes.AddRange(interfaces);
        return new(name.Length > 0 ? name : general.Value("Name", label),
            author.Length > 0 ? author : general.Value("Author"), "Quaver", modes.ToArray());
    }

    private Sprite? Image(string path, float fps = 0) => art.Get(folder + "/" + path, fps)
        ?? (shared ? art.Get("sharedk/" + path, fps) : null);

    private float Offset(string name, float fallback = 0) => config.Number(name, fallback, -1366, 1366) * Unit;
    private float Scale(string name, float fallback = 100) => config.Number(name, fallback, 0, 500) / 100;

    private SkinLane[] Lanes()
    {
        float width = config.Number("ColumnSize", keys == 4 ? 85 : 58, 8, 384) * Unit;
        float gap = Math.Max(-width * .8f, Offset("NotePadding"));
        float[] Fallbacks(string name) => config.List(name + "Fallbacks", keys, 1, 1, 32);
        var taps = Fallbacks("HitObject");
        var bodies = Fallbacks("HoldBody");
        var tails = Fallbacks("HoldEnd");
        var receptors = Fallbacks("Receptor");
        var mines = Fallbacks("Mine");
        var angles = config.List("HitObjectRotations", keys, 0, -360, 360);
        var keyAngles = config.List("ReceptorRotations", keys, 0, -360, 360);
        bool legacy = config.Flag("UseAndRotateHitObjectSheet");
        if (legacy && !config.ContainsKey("HitObjectRotations"))
            angles = keys == 4 ? [90, 0, 180, 270] : [90, 135, 180, 0, 180, 225, 270];
        var flash = Image("lighting/hitlighting", config.Number("HitLightingFps", 60, 1, 240));
        var glow = Image("lighting/holdlighting", config.Number("HoldLightingFps", 60, 1, 240));
        var lanes = new SkinLane[keys];
        for (int i = 0; i < keys; i++)
        {
            Sprite? Rotated(Sprite? sprite, float angle) => angle != 0 && sprite != null
                ? sprite with { Rotation = angle } : sprite;
            Sprite? Part(string stem, float[] map, float fps = 0) => art.Get($"{folder}/{stem}-{i + 1}", fps)
                ?? (shared ? art.Get($"sharedk/{stem}-{(int)map[i]}", fps) : null);
            Sprite? Note(string part, float[] map) => art.Note(folder, part, i + 1, sheets, perLane, colors)
                ?? (shared ? art.Note("sharedk", part, (int)map[i], sheets, perLane, colors) : null);
            float angle = config.Flag("RotateHitObjectsByColumn", legacy) ? angles[i] : 0;
            float keyAngle = config.Flag("RotateReceptorsByColumn") ? keyAngles[i] : 0;
            var tap = Rotated(Note("hitobject", taps), angle);
            var head = Rotated(Note("holdhitobject", taps), angle) ?? tap;
            var mine = Rotated(Note("mine", mines), angle);
            var up = Rotated(Part("receptors/receptor-up", receptors), keyAngle);
            var down = Rotated(Part("receptors/receptor-down", receptors), keyAngle);
            lanes[i] = new(width, gap, 0, tap ?? head, head,
                Part("hitobjects/note-holdbody", bodies, config.Number("HoldBodyFps", 30, 1, 240)),
                config.Flag("DrawLongNoteEnd", true) ? Part("hitobjects/note-holdend", tails) : null,
                up ?? down, down ?? up,
                Flash: Rotated(flash, config.Flag("HitLightingColumnRotation") ? angles[i] : 0),
                Glow: Rotated(glow, config.Flag("HoldLightingColumnRotation") ? angles[i] : 0),
                LightColor: config.Color($"ColumnColor{i + 1}", 0xffffffff))
            { Special = mine == null ? null : new(mine) };
        }
        return lanes;
    }

    private SkinMode Mode(SkinLane[] lanes, SkinMenus menus)
    {
        var stage = new ReceptorStage(config.Number("StageReceptorPadding", 0, 0, 256) * Unit,
            Offset("ColumnAlignment"), Offset("ReceptorPosOffsetY"), Offset("HitPosOffsetY"),
            Offset("ColumnLightingOffsetY"), config.Number("ColumnLightingScale", 1, 0, 10),
            !config.Flag("DrawLongNoteEnd", true), Image("stage/stage-bgmask"), Image("stage/stage-timingbar"),
            Image("lanecover/cover-top"), Image("lanecover/cover-bottom"),
            Offset("HitLightingX"), Offset("HitLightingY"), Scale("HitLightingScale"), Scale("HoldLightingScale"));
        uint alpha = (uint)MathF.Round(255 * config.Number("BgMaskAlpha", 1, 0, 1));
        for (int i = 0; i < keys; i++) lanes[i] = lanes[i] with { Color = alpha };
        float fps = config.Number("JudgementHitBurstFps", 30, 1, 240);
        var ratings = grades.Select(name => art.Get("judgements/judge-" + name, fps)).ToArray();
        string align = config.Value("HealthBarKeysAlignment").ToLowerInvariant();
        var back = art.Get("health/health-background");
        var fill = art.Get("health/health-foreground");
        var hud = new SkinHud(art.Digits("score"), art.Digits("combo"), 240 + Offset("ComboPosY", -40),
            null, null, null, Scale("ComboDisplayScale", 45), Burst: art.Get("combo/combo-alert-1"))
        {
            Counters = new(Offset("ComboPosX"), Scale("ScoreDisplayScale", 18),
                Scale("AccuracyDisplayScale", 18), config.Number("JudgementHitBurstScale", 100, 1, 480) * Unit),
            Gauge = back == null && fill == null ? null : new(back, fill,
                !config.Value("HealthBarType").Equals("Horizontal", StringComparison.OrdinalIgnoreCase),
                align == "leftstage", align == "topleft", Scale("HealthBarScale"),
                Offset("HealthBarPosOffsetX"), Offset("HealthBarPosOffsetY"))
        };
        return new(lanes, KeysUnderNotes: !config.Flag("ReceptorsOverHitObjects", true),
            HeightScale: config.Number("WidthForNoteHeightScale", 0, 0, 384) * Unit,
            Left: Image("stage/stage-left-border"), Right: Image("stage/stage-right-border"),
            Bottom: Image("stage/stage-hitposition-overlay"), Top: Image("stage/stage-distant-overlay"),
            JudgementLine: false, Ratings: ratings, ScorePosition: 240 + Offset("JudgementBurstPosY", 108),
            StageLight: Image("lighting/column-lighting"), Hud: hud, Menus: menus,
            BarHeight: config.Number("TimingBarPixelSize", 2, 0, 32), BarColor: config.Color("TimingLineColor", 0xffffffff))
        { Stage = stage };
    }
}
