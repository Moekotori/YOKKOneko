using YokkoNeko.Core.Skins;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

internal static class ManiaSkinChecks
{
    private static void Check(bool value, string label)
    {
        if (!value) throw new Exception(label);
    }

    public static void Run(string root, byte[] png)
    {
        string skin = Directory.CreateDirectory(Path.Combine(root, "mania-art")).FullName;
        Directory.CreateDirectory(Path.Combine(skin, "alt", "digits"));
        File.WriteAllText(Path.Combine(skin, "skin.ini"), """
            [General]
            Name: Circles
            Version: latest
            ComboBurstRandom: 1
            [Fonts]
            ScorePrefix: "digits\num"
            ScoreOverlap: 4
            [Mania]
            Keys: 7
            ColumnWidth: 45
            """);
        File.WriteAllText(Path.Combine(skin, "alt", "skin.ini"), """
            [Mania]
            Keys: 4
            ColumnWidth: 55
            HitPosition: 480
            ColourHold: 1,2,3,128
            ColourBreak: 4,5,6
            StageHint: missing-path
            NoteFlipWhenUpsideDown1T: 0
            [Mania]
            Keys: 7
            UpsideDown: 1
            KeyFlipWhenUpsideDown0D: 0
            NoteFlipWhenUpsideDown0H: 0
            NoteImage3: star@2x.png
            """);
        for (int i = 0; i < 10; i++)
            File.WriteAllBytes(Path.Combine(skin, "alt", "digits", $"num-{i}@2x.png"), png);
        foreach (var file in new[] { "mania-note1", "mania-note2", "mania-key1", "mania-stage-hint",
            "alt/mania-note1", "alt/star@2x", "comboburst-mania-0", "comboburst-mania-1", "scorebar-marker" })
            File.WriteAllBytes(Path.Combine(skin, file + ".png"), png);
        var store = new SkinStore(Path.Combine(root, "mania-installed"), _ => PixelBox(30, 54, 4, 16, 26, 48));
        var id = store.Install(skin, "alt/skin.ini", default).Installed!.Id;
        var four = store.Prepare(id, 4, default);
        var lane = four.Mode.Lanes[0];
        Check(four.ImageNames![lane.Tap!.Frames[0]] == "alt/mania-note1.png" &&
            four.Mode is { HitPosition: 480, Hint: not null } && lane.Tail!.Flip && !four.Mode.Lanes[1].Tail!.Flip,
            "prefer preset sprites, fall back to main stage and flip modern tails independently");
        Check(four.Mode.Hud is { Score.Overlap: 4, Combo: not null, Burst.Frames.Length: 2, BurstSide: 1,
            ManiaCombo: { Hold: 0x01020380, Break: 0x040506ff, RandomBursts: true } }, "inherited font and combo");
        Check(four.Mania is { ModernMeter: true, Score: { Height: 10, PercentEnd: 0 } }, "visible HD score height");
        var seven = store.Prepare(id, 7, default);
        Check(seven.Mode.Lanes[0] is { Tap.Flip: true, Head.Flip: false, Key.Flip: true, Pressed.Flip: false }
            && seven.Mode.Lanes[3].Tap is { HiDpi: true } && seven.Mode.Hint!.Flip, "upscroll fallback and HD tap");
        CheckMetrics();
    }

    private static SkinPixels PixelBox(int width, int height, int left, int top, int end, int bottom)
    {
        byte[] bytes = new byte[width * height * 4];
        for (int y = top; y < bottom; y++)
            for (int x = left; x < end; x++) bytes[(y * width + x) * 4 + 3] = 255;
        return new(width, height, [bytes]);
    }

    private static void CheckMetrics()
    {
        var glyphs = Enumerable.Repeat<Sprite?>(new Sprite([0]), 13).ToArray();
        glyphs[11] = new([1]);
        var mode = SkinMode.Default(4) with { Hud = new(new(glyphs, 10), null, 100, new([2]), null, null) };
        var background = PixelBox(1366, 768, 1200, 12, 1366, 52);
        for (int y = 60; y < 96; y++)
            Array.Fill(background.Strips[0], (byte)255, (y * 1366 + 1280) * 4, 86 * 4);
        var images = new Dictionary<int, SkinPixels> { [0] = PixelBox(20, 44, 2, 14, 18, 32),
            [1] = PixelBox(4098, 44, 2, 14, 22, 32), [2] = background };
        ManiaDisplay Measure() => ManiaDisplay.Measure(mode, images, null, default);
        Check(Measure() is { ModernMeter: false, Score: { PercentEnd: > 0 and < .01f, MaxOverlap: 2 },
            Panels: { Score.Center: 32, Accuracy.Center: 84 } }, "isolate percent, preserve digit ink and fit panels");
        images[1] = PixelBox(4098, 44, 4000, 0, 4098, 44);
        Check(Measure().Score!.PercentEnd == 0, "right-edge decoration cannot displace digits");
        images[1] = PixelBox(4098, 44, 0, 0, 4098, 44);
        Check(Measure() is { Score.PercentEnd: -1, Panels: null }, "opaque banner retains native fallback");
    }
}
