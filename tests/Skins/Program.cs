using System.IO.Compression;
using YokkoNeko.Core.Skins;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

static void Check(bool value, string label)
{
    if (!value) throw new Exception(label);
}

static byte[] PercyBody()
{
    // A one-pixel wide Photoshop-style TIFF, with the first nonzero row on the second GPU strip.
    const int height = 4097, bits = 8 + 2 + 9 * 12 + 4, pixels = bits + 8;
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write("II*\0"u8);
    writer.Write(8);
    writer.Write((ushort)9);
    void Field(ushort tag, int value, int count = 1)
    {
        writer.Write(tag);
        writer.Write((ushort)(count == 1 ? 4 : 3));
        writer.Write(count);
        writer.Write(value);
    }
    Field(256, 1);
    Field(257, height);
    Field(258, bits, 4);
    Field(259, 1);
    Field(262, 2);
    Field(273, pixels);
    Field(277, 4);
    Field(279, height * 4);
    Field(338, 1);
    writer.Write(0);
    writer.Write(0x0008000800080008L);
    writer.Write(new byte[(height - 1) * 4]);
    writer.Write(new byte[] { 128, 64, 0, 128 });
    return stream.ToArray();
}

string root = Directory.CreateTempSubdirectory("neko-skins-").FullName;
try
{
    var store = new SkinStore(Path.Combine(root, "library"), _ => new SkinPixels(1, 1, [new byte[4]]));
    var session = new SkinSession(store);
    if (args.Length > 0)
    {
        foreach (string path in args)
        {
            try
            {
                var item = store.Install(path, default);
                foreach (int keys in item.Keys)
                {
                    var prepared = store.Prepare(item.Id, keys, default);
                    var lanes = prepared.Mode.Lanes;
                    Console.WriteLine($"{item.Name} {keys}K: {lanes.Count(l => l.Tap != null)} taps, " +
                        $"{lanes.Count(l => l.Body != null)} bodies, {prepared.Images.Count} images");
                }
                store.Remove(item.Id);
            }
            catch (Exception ex)
            {
                Environment.ExitCode = 1;
                Console.WriteLine($"{Path.GetFileName(path)}: {ex.Message}");
            }
        }
        return;
    }
    byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
    string directory = Path.Combine(root, "osu");
    Directory.CreateDirectory(Path.Combine(directory, "Notes"));
    File.WriteAllText(Path.Combine(directory, "SKIN.INI"), """
        [General]
        Name: 投皮
        Author: Test
        Version: latest
        [Fonts]
        ScorePrefix: Notes/Number
        ScoreOverlap: 2
        ComboPrefix: Notes/Number
        ComboOverlap: -3
        [Mania]
        Keys: 4
        ColumnStart: 120
        ComboPosition: 245
        StageBottom: mask
        HitPosition: 464
        BarlineHeight: 3
        ColourBarline: 127,64,32,200
        ColumnWidth: 54,65
        NoteImage0: notes\A.png
        NoteImage0L: Notes/long
        NoteImage0T: Blank
        NoteBodyStyle1: Stretch
        Colour1: 2,3,4,0
        [Mania]
        Keys: 7
        UpsideDown: 1
        """);
    foreach (var name in new[] { "Notes/a-0@2x.png", "Notes/a-1@2x.png", "Notes/long.png",
        "blank.png", "mania-note1.png", "mania-note2.png", "mania-noteS.png" })
        File.WriteAllBytes(Path.Combine(directory, name), png);
    File.WriteAllBytes(Path.Combine(directory, "Notes/long.png"), PercyBody());
    foreach (var sound in new[] { "soft-hitnormal.ogg", "drum-hitclap.wav", "combobreak.mp3" })
        File.WriteAllBytes(Path.Combine(directory, sound), [1, 2, 3]);
    for (int i = 0; i < 10; i++) File.WriteAllBytes(Path.Combine(directory, $"Notes/Number-{i}.png"), png);
    Directory.CreateDirectory(Path.Combine(directory, "lane cover", "fade"));
    foreach (string file in new[] { "mask.png", "scorebar-bg.png", "pause-overlay.png", "menu-background.png",
                 "ranking-panel.png", "lane cover/fade/mania-key1.png" })
        File.WriteAllBytes(Path.Combine(directory, file), png);
    string osk = Path.Combine(root, "test.osk");
    ZipFile.CreateFromDirectory(directory, osk, CompressionLevel.Optimal, true);
    var view = session.Import(osk, default);
    var lane = view.Skin.Mode.Lanes[0];
    var strips = view.Skin.Images[lane.Body!.Frames[0]].Strips;
    Check(strips.Length == 2 && strips[0].Length == 4096 * 4 && strips[0].All(b => b == 0)
        && strips[1].SequenceEqual(new byte[] { 255, 128, 0, 128 }), "TIFF alpha and strip boundary");
    Check(lane.Tap is { HiDpi:true, Frames.Length:2 } && lane.BodyStyle == 3 && lane.Tail != lane.Head,
        "case-insensitive HD frames and transparent Percy tail");
    Check(lane.Color == 0x02030400 && view.Skin.Mode.Lanes[1].BodyStyle == 0, "per-column settings");
    var id = view.Selection.Selected;
    Check(view.Skin.Mode is { ColumnStart: 120, Bottom: not null, Covers.Length: 1,
        Hud: { ComboPosition: 245, Combo.Overlap: -3, Score.Overlap: 2, ScoreBar: not null },
        Menus: { Pause: not null, Results: not null } }, "stage masks and interface assets");
    Check(session.PrepareMenu(default)?.Images.Count == 1, "load only the menu assets");
    Check(view.Skin.Mode is { BarHeight: 3, BarColor: 0x7f4020c8 }, "barline settings");
    var output = new SampleOutput();
    var sounds = await session.BindSoundsAsync(view.Skin.Mode, output, default);
    Check(sounds != null && output.Prepared.Length == 3 && !output.Prepared.Any(File.Exists), "temporary sample binding");
    sounds!.Hit(new(8, 0, 3, 0), new(0, 500) { SampleSet = 2, Volume = 40 });
    sounds.Hit(new(8, 2, 3, 80), new(0, 500));
    sounds.BreakCombo();
    Check(output.Gains.SequenceEqual(new[] { .4, .4, .8, .8, 1 }), "layered sample sets and inherited volume");
    await sounds.ReleaseAsync();
    Check(output.Prepared.Length == 0, "release after round");
    Check(SkinGeometry.Stage(1920, 2.25f, 180, 120, 0) == (270f, 405f), "legacy stage placement");
    var layout = new SkinLayout(25, 10, true, false, 1);
    session.SetDisplay(.7f, layout);
    Check(session.SwitchMode(7, default).Selection.Selected == Guid.Empty, "independent modes");
    Check(session.Select(id, default).Skin.Mode.Lanes[3].Tap!.Flip, "7K reverse");
    session = new SkinSession(store);
    Check(session.Open(default).Selection == new SkinSelection(id, id, 7, .7f, layout), "saved skin settings");
    Check(session.PrepareRound(4, default).Layout == layout && session.PrepareRound(7, default).Layout == default,
        "independent covers by chart mode");
    Check(session.PrepareRound(4, default).Skin!.Mode.HitPosition == 464, "round picks chart mode");
    Check(session.RemoveCurrent(default).Selection.Four == Guid.Empty && File.Exists(osk), "remove owned copy only");
    var nested = Directory.CreateDirectory(Path.Combine(root, "nested")).FullName;
    Directory.CreateDirectory(Path.Combine(nested, "Notes4K"));
    File.WriteAllText(Path.Combine(nested, "skin.ini"), """
        [Mania]
        Keys:4
        NoteImage0L:Notes4K/mania-note1L
        [Mania]
        Keys:7
        ColumnWidth:50
        NoteImage0:missing/white
        """);
    foreach (string name in new[] { "mania-note1", "mania-note2", "mania-note1L" })
        File.WriteAllBytes(Path.Combine(nested, "Notes4K", name + ".png"), png);
    var recovered = session.Import(nested, default);
    Check(recovered.Selection.Keys == 7 && recovered.Notice == SkinNotice.MissingNotes,
        "missing textures retain the declared layout and warn");
    Check(session.PrepareRound(7, default).Skin!.Mode.Lanes.All(l => l.Tap == null), "no cross-mode substitutions");
    var installedId = recovered.Selection.Selected;
    session.SwitchMode(4, default);
    Check(session.Select(installedId, default).Skin.Mode.Lanes.All(l => l.Tap != null), "nested mania textures");
    session.RemoveCurrent(default);
    Check(SkinGeometry.CutTail(5, 30, 10, .5f) == 25 && SkinGeometry.CutTail(5, 2, 10, 1) == 5, "visual cut");

    string dance = Directory.CreateDirectory(Path.Combine(root, "bundle", "NoteSkins", "dance", "Test")).FullName;
    string graphics = Directory.CreateDirectory(Path.Combine(root, "bundle", "Themes", "Test", "Graphics")).FullName;
    File.WriteAllText(Path.Combine(graphics, "..", "metrics.ini"), "[Global]");
    File.WriteAllBytes(Path.Combine(graphics, "ScreenGameplay lane cover.png"), png);
    File.WriteAllBytes(Path.Combine(graphics, "ScreenEvaluation background.jpg"), png);
    File.WriteAllText(Path.Combine(dance, "metrics.ini"), "[NoteDisplay]\nStopDrawingHoldBodyOffsetFromTail=-32");
    File.WriteAllText(Path.Combine(dance, "NoteSkin.lua"), """
        local t = {}
        t.ButtonRedir = { Left = "Down", Right = "Down" }
        t.Rotate = { Left = 90, Right = -90, Up = 180 }
        error("must never execute")
        """);
    File.WriteAllText(Path.Combine(dance, "Down Tap Note.redir"), "Circle");
    foreach (var name in new[] { "_Circle 1x8 (doubleres).png", "Down Hold Body Active.png",
        "Down Hold BottomCap Active.png", "Down Go Receptor.png" })
        File.WriteAllBytes(Path.Combine(dance, name), png);
    string smzip = Path.Combine(root, "dance.smzip");
    ZipFile.CreateFromDirectory(Path.Combine(root, "bundle"), smzip, CompressionLevel.Fastest, true);
    var field = session.Import(smzip, default).Skin.Mode;
    Check(field.Top != null && field.Menus?.Results != null, "bundled Etterna static theme and cover");
    Check(field is { Keys:4, BodyStop:-.5f } && field.Lanes[0].Tap is { Rows:8, Rotation:90 } &&
        field.Lanes[3].Tap!.Rotation == -90 && field.Lanes.All(l => l.ActiveBody != null && l.Key != null),
        "dance mapping, redir, metrics, animation grid");

    string kb = Directory.CreateDirectory(Path.Combine(root, "kb7")).FullName;
    File.WriteAllText(Path.Combine(kb, "metrics.ini"), "[Global]");
    File.WriteAllBytes(Path.Combine(kb, "_Key Tap Note 4x8.png"), png);
    File.WriteAllBytes(Path.Combine(kb, "_Space Tap Note 1x8.png"), png);
    field = session.Import(kb, default).Skin.Mode;
    Check(field.Keys == 7 && field.Lanes[0].Tap!.Columns == 4 && field.Lanes[3].Tap!.Columns == 1, "kb7");
    string bad = Path.Combine(root, "bad.zip");
    using (var zip = ZipFile.Open(bad, ZipArchiveMode.Create)) zip.CreateEntry("../skin.ini");
    try { session.Import(bad, default); throw new Exception("invalid archive accepted"); }
    catch (InvalidDataException) { }
    Check(store.List().Length == 2 && session.Open(default).Selection.Keys == 7, "failed import isolation");
    var chart = ChartReader.ReadMania("""
        osu file format v14
        [General]
        Mode:3
        [Difficulty]
        CircleSize:4
        [TimingPoints]
        100,500
        200,-50,4,2,0,55,0,0
        600,400,3,3,0,80,1,8
        [HitObjects]
        64,192,100,1,0
        64,192,350,1,0
        64,192,700,128,8,800:2:3:0:65:
        """u8);
    Check(chart.Lane(0)[0].BeatColor == 0 && chart.Lane(0)[1].BeatColor == 1 &&
        chart.Lane(0)[2].BeatColor == 3, "beat rows across timing changes");
    Check(chart.Timing.NextBar(0) == 100 && chart.Timing.NextBar(100) == 1800 &&
        chart.Timing.NextBar(1800) == 3000, "barline skips first measure and ignores SV");
    Check(chart.Timing.SamplePointAt(350) is { SampleSet: 2, Volume: 55 } &&
        chart.Lane(0)[2].Sample == new HitSample(8, 2, 3, 65), "hold hit sample and timing bank");
    var judge = new Judgement(chart);
    Check(judge.Apply(new(-100, 0, true)) == null && judge.Apply(new(-90, 0, false)) == null &&
        judge.Apply(new(100, 0, true)) != null && judge.Apply(new(100, 0, true)) == null,
        "only one sound for an accepted note");
    Console.WriteLine("Skin checks passed");
}
finally { Directory.Delete(root, recursive: true); }
