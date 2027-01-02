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
    var store = new SkinStore(Path.Combine(root, "library"), NoteThemeChecks.Decode);
    var session = new SkinSession(store);
    SkinView Import(string path, string? configuration = null) =>
        session.Import(path, configuration, default).View ?? throw new Exception("expected a single skin");
    if (args.Length > 0)
    {
        void Probe(SkinInfo item, string origin)
        {
            foreach (int keys in item.Keys)
            {
                var prepared = store.Prepare(item.Id, keys, default);
                var lanes = prepared.Mode.Lanes;
                Console.WriteLine($"{origin} | {item.Name} {keys}K: {lanes.Count(l => l.Tap != null)} taps, " +
                    $"{lanes.Count(l => l.Body != null)} bodies, {prepared.Images.Count} images");
            }
            store.Remove(item.Id);
        }
        foreach (string path in args)
        {
            string name = Path.GetFileName(path);
            try
            {
                var (single, options) = store.Install(path, null, default);
                if (single != null) Probe(single, name);
                foreach (var config in options)
                {
                    try { Probe(store.Install(path, config.Id, default).Installed!, $"{name}/{config.Id}"); }
                    catch (Exception ex)
                    {
                        Environment.ExitCode = 1;
                        Console.WriteLine($"{name}/{config.Id}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Environment.ExitCode = 1;
                Console.WriteLine($"{Path.GetFileName(path)}: {ex.Message}");
            }
        }
        return;
    }
    NoteThemeChecks.Run(root);
    BmsSkinChecks.Run(root);
    byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
    ManiaSkinChecks.Run(root, png);
    ImportedDeckChecks.Run(root, png);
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
    foreach (var sound in new[] { "soft-hitnormal.ogg", "drum-hitclap.wav", "combobreak.mp3",
        "soft-sliderslide.wav", "normal-sliderwhistle.ogg", "menuclick.ogg", "menuback.wav" })
        File.WriteAllBytes(Path.Combine(directory, sound), [1, 2, 3]);
    for (int i = 0; i < 10; i++) File.WriteAllBytes(Path.Combine(directory, $"Notes/Number-{i}.png"), png);
    Directory.CreateDirectory(Path.Combine(directory, "lane cover", "fade"));
    foreach (string file in new[] { "mask.png", "scorebar-bg.png", "pause-overlay.png", "menu-background.png",
                 "ranking-panel.png", "lane cover/fade/mania-key1.png" })
        File.WriteAllBytes(Path.Combine(directory, file), png);
    string osk = Path.Combine(root, "test.osk");
    ZipFile.CreateFromDirectory(directory, osk, CompressionLevel.Optimal, true);
    var view = Import(osk);
    var lane = view.Skin.Mode.Lanes[0];
    Check(view.Skin.ImageNames?[lane.Tap!.Frames[0]].Equals("Notes/a-0@2x.png", StringComparison.OrdinalIgnoreCase) == true,
        "retain relative skin sprite names for osu! storyboards");
    var strips = view.Skin.Images[lane.Body!.Frames[0]].Strips;
    Check(strips.Length == 2 && strips[0].Length == 4096 * 4 && strips[0].All(b => b == 0)
        && strips[1].SequenceEqual(new byte[] { 255, 128, 0, 128 }), "TIFF alpha and strip boundary");
    Check(lane.Tap is { HiDpi:true, Frames.Length:2 } && lane.BodyStyle == 3 && lane.Tail != lane.Head,
        "case-insensitive HD frames and transparent Percy tail");
    Check(lane.Color == 0x02030400 && view.Skin.Mode.Lanes[1].BodyStyle == 0, "per-column settings");
    var id = view.Selection.Selected;
    Check(view.Skin.Mode is { ColumnStart: 120, Bottom: not null, Covers.Length: 1,
        Hud: { ComboPosition: 245, Combo.Overlap: -3, Score.Overlap: 2, ScoreBar: not null } }, "stage masks and HUD");
    Check(!view.Skin.ImageNames!.Any(n => n is "pause-overlay.png" or "menu-background.png" or "ranking-panel.png"),
        "menu, pause and result images excluded from the package");
    using (var package = ZipFile.Open(Path.Combine(root, "library", $"{id:N}.skin"), ZipArchiveMode.Update))
    {
        Check(package.GetEntry("sounds/menuclick.ogg") == null && package.GetEntry("sounds/menuback.wav") == null,
            "menu sounds excluded from the package");
        // Old installations include a Menus object. A missing pause image must not prevent gameplay.
        var metadata = package.GetEntry("skin.json")!;
        using var stream = metadata.Open();
        var json = System.Text.Json.Nodes.JsonNode.Parse(stream)!;
        json["Modes"]![0]!["Menus"] = System.Text.Json.Nodes.JsonNode.Parse("""{"Pause":{"Frames":[99999]}}""");
        stream.SetLength(0);
        stream.Position = 0;
        System.Text.Json.JsonSerializer.Serialize(stream, json);
    }
    Check(store.Prepare(id, 4, default).Images.Count == view.Skin.Images.Count, "ignore legacy menu references");
    Check(view.Skin.Mode is { BarHeight: 3, BarColor: 0x7f4020c8 }, "barline settings");
    var output = new SampleOutput();
    var sounds = await session.BindSoundsAsync(view.Skin, output, default);
    Check(sounds != null && output.Prepared.Length == 5 && !output.Prepared.Any(File.Exists), "temporary sample binding");
    sounds!.Hit(new(8, 0, 3, 0), new(0, 500) { SampleSet = 2, Volume = 40 });
    sounds.Hit(new(8, 2, 3, 80), new(0, 500));
    sounds.BreakCombo();
    Check(output.Gains.SequenceEqual(new[] { .4, .4, .8, .8, 1 }), "layered sample sets and inherited volume");
    var hold = new Note(0, 100, 900) { Sample = new(2, 2, 3, 55) };
    var holdJudge = new Judgement(new PlayChart(4, [hold]));
    holdJudge.Apply(new(100, 0, true));
    sounds.BeginHold(hold, new(0, 500));
    sounds.SyncHolds(holdJudge);
    sounds.SyncHolds(holdJudge);
    Check(output.Loops.Count == 2 && output.Loops.Values.All(v => v == .55), "one loop per layer and no retrigger");
    sounds.StopHolds(false);
    Check(output.Loops.Count == 0, "pause clears loop voices");
    holdJudge.Resume(1);
    sounds.SyncHolds(holdJudge);
    Check(output.Loops.Count == 2, "regrip restarts both loop voices");
    holdJudge.Apply(new(900, 0, false));
    sounds.SyncHolds(holdJudge);
    Check(output.Loops.Count == 0, "no lingering sound at the tail");
    await sounds.ReleaseAsync();
    Check(output.Prepared.Length == 0, "release after round");
    Check(SkinGeometry.Stage(1920, 2.25f, 180, 120, 0) == (270f, 405f), "legacy stage placement");
    var layout = new SkinLayout(25, 10, true, false, 1, Tilt: 55);
    Check(new SkinLayout(Tilt: -1).Limited().Tilt == 0 && new SkinLayout(Tilt: 100).Limited().Tilt == 85,
        "bounded lane perspective keeps the entrance visible");
    session.SetDisplay(.7f, layout);
    Check(session.SwitchMode(7, default).Selection.Selected == store.NoteThemes[0].Id, "independent modes");
    Check(session.Select(id, default).Skin.Mode.Lanes[3].Tap!.Flip, "7K reverse");
    session = new SkinSession(store);
    var saved = new SkinSelection(id, id, 7, .7f, layout) { Cut7 = 0, ManualSeven = true };
    Check(session.Open(default).Selection == saved, "saved skin settings");
    var chart4 = new PlayChart(4, [hold]);
    var chart7 = new PlayChart(7, [hold]);
    var legacy = new SkinSelection(Seven: id, Cut: .6f, Layout7: layout);
    Check(legacy.ManualSeven && legacy.Trim(7, false) == .6f &&
        legacy.WithDisplay(.2f, default, false).Trim(7, false) == .6f &&
        legacy.Display(7, true).Top == layout.Top, "inherit old shared settings before first edit");
    Check(session.PrepareRound(chart4, default).Layout == layout && session.PrepareRound(chart7, default).Layout == default,
        "independent covers by chart mode");
    Check(session.PrepareRound(chart4, default).Skin!.Mode.HitPosition == 464, "round picks chart mode");
    var choices = session.RoundChoices(chart4);
    Check(choices.Selected == id && choices.Items.Any(i => i.Id == id) && choices.Items.All(i => i.Keys.Contains(4)),
        "pause picker follows chart mode");
    var beforePreview = store.Restore();
    var preview = session.PreviewRound(chart4, Guid.Empty, default);
    Check(preview.Layout == layout with { Variant = 0 } && store.Restore() == beforePreview &&
        session.RoundChoices(chart4).Selected == id, "preview leaves both the session and saved choice unchanged");
    var brick = store.NoteThemes[0].Id;
    Check(session.SelectRound(chart4, Guid.Empty, default).Skin?.Id == brick &&
        store.Restore() == saved with { Four = brick, Layout4 = layout with { Variant = 0 } },
        "switch to built-in without changing 7K or the menu mode");
    Check(session.SelectRound(chart4, id, default).Skin?.Mode.Keys == 4 && new SkinSession(store).RoundChoices(chart4).Selected == id,
        "apply and remember the paused chart's skin");
    var activeSkin = session.PreviewRound(chart4, null, default);
    var adjusted = activeSkin.Layout with { Top = 12, Bottom = 6 };
    session.ApplyRound(activeSkin, .3f, adjusted, default);
    Check(store.Restore() == saved with { Cut = .3f, Layout4 = adjusted } &&
        new SkinSession(store).PrepareRound(chart7, default).Cut == 0,
        "4K trim leaves 7K and the menu mode unchanged");
    var sevenLayout = new SkinLayout(8, 3, MuteHits: true, Tilt: 37);
    session.ApplyRound(session.PreviewRound(chart7, Guid.Empty, default), .9f, sevenLayout, default);
    session = new SkinSession(store);
    var sync = session.RoundChoices(chart4).Items.Single(item => item.Id == id);
    session.ChooseActive(sync, manual: false);
    var sevenRound = session.PrepareRound(chart7, default);
    Check(sevenRound.Skin?.Id == brick && sevenRound.Cut == .9f && sevenRound.Layout == sevenLayout &&
        session.PrepareRound(chart4, default).Cut == .3f && session.Selected(chart4) == id,
        "auto-sync preserves a deliberate 7K built-in choice");
    session.ChooseActive(sync, manual: true);
    Check(session.Selected(chart7) == id && !store.Restore().ManualSeven, "explicit sync resumes following");
    var automatic = new PlayChart(7, [hold], bms: new(7, true, true));
    Check(session.SelectRound(automatic, id, default).Skin?.PackageId == id &&
        session.RoundChoices(automatic).Selected == id, "compatible BMS package");
    session.ApplyRound(session.PreviewRound(automatic, null, default), .5f, adjusted, default);
    session = new SkinSession(store);
    Check(session.PrepareRound(automatic, default).Layout == adjusted &&
        session.PrepareRound(chart7, default).Layout == sevenLayout && session.PrepareRound(chart7, default).Cut == .9f,
        "auto-scratch BMS cannot change 7K trim, covers or sound");
    session.SwitchMode(4, default);
    session.SetDisplay(.7f, layout with { Variant = SkinLayout.HideStageCover });
    Check(store.Restore().Layout.Variant == SkinLayout.HideStageCover &&
        session.PrepareRound(chart7, default).Layout.Variant == 0, "disable only this mode's stage artwork");
    session.SwitchMode(7, default);
    var removed = session.RemoveCurrent(default).Selection;
    Check(removed.Four == store.NoteThemes[0].Id && removed.Seven == removed.Four && File.Exists(osk) &&
        session.RoundChoices(automatic).Selected == store.BmsThemes[0].Id, "remove owned copy and BMS reference");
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
    var recovered = Import(nested);
    Check(recovered.Selection.Keys == 7 && recovered.Notice == SkinNotice.MissingNotes,
        "missing textures retain the declared layout and warn");
    Check(session.PrepareRound(chart7, default).Skin!.Mode.Lanes.All(l => l.Tap == null), "no cross-mode substitutions");
    var installedId = recovered.Selection.Selected;
    session.SwitchMode(4, default);
    Check(session.Select(installedId, default).Skin.Mode.Lanes.All(l => l.Tap != null), "nested mania textures");
    session.RemoveCurrent(default);
    Check(SkinGeometry.CutTail(5, 30, 10, .5f) == 25 && SkinGeometry.CutTail(5, 2, 10, 1) == 5, "visual cut");

    string ui = Directory.CreateDirectory(Path.Combine(root, "interface")).FullName;
    File.WriteAllText(Path.Combine(ui, "skin.ini"), "[General]\nName: Interface\nLayeredHitSounds: 0");
    try { Import(ui); throw new Exception("empty metadata accepted as skin"); }
    catch (InvalidDataException) { }
    File.WriteAllBytes(Path.Combine(ui, "menu-button-background.png"), png);
    File.WriteAllBytes(Path.Combine(ui, "pause-overlay.png"), png);
    File.WriteAllBytes(Path.Combine(ui, "normal-hitnormal.wav"), [1, 2, 3]);
    try { Import(ui); throw new Exception("menu-only skin accepted"); }
    catch (InvalidDataException) { }
    File.WriteAllBytes(Path.Combine(ui, "scorebar-bg.png"), png);
    var common = Import(ui);
    Check(common.Notice == SkinNotice.InterfaceOnly && common.Skin.Mode is
        { Keys: 4, LayeredSounds: false, Hud.ScoreBar: not null } && common.Skin.Images.Count == 1,
        "osu! gameplay HUD with built-in lanes");
    session.SwitchMode(7, default);
    Check(session.Select(common.Selection.Selected, default).Skin.Mode is { InterfaceOnly: true, Keys: 7 },
        "interface skin available for both key counts");
    using (var files = store.OpenSounds(common.Selection.Selected, default))
        Check(files.Paths.Count == 1, "interface skin keeps hitsounds");
    session.RemoveCurrent(default);

    string collection = Path.Combine(root, "collection.zip");
    using (var pack = ZipFile.Open(collection, ZipArchiveMode.Create, System.Text.Encoding.GetEncoding(936)))
    {
        void Add(string entry, byte[] contents)
        {
            using var stream = pack.CreateEntry(entry).Open();
            stream.Write(contents);
        }
        Add("甲/skin.ini", "[Mania]\nKeys: 4\nColumnWidth: 46"u8.ToArray());
        Add("甲/Orbs/Skin.ini", "[Mania]\nKeys: 7\nNoteImage0: tap\nNoteImage0L: 7k/old/body\nColumnWidth: 48"u8.ToArray());
        Add("甲/Orbs/tap.png", png);
        Add("甲/7k/body.png", png);
        Add("甲/7k/keys/key1.png", png);
        Add("甲/7k/keys/key1D.png", png);
        Add("甲/normal-hitnormal.ogg", [1, 2, 3]);
        Add("乙/skin.ini", "[Mania]\nKeys: 4\nColumnWidth: 50"u8.ToArray());
        Add("乙/mania-note2.png", png);
    }
    var before = session.Open(default);
    var request = session.Import(collection, null, default);
    Check(request.View == null && request.Choices.Length == 3 && request.Choices.Contains(("甲/Orbs/Skin.ini", "甲/Orbs"))
        && before.Selection == store.Restore() && before.Installed.Length == store.List().Length,
        "GBK collection and alternate ini discovery must not install anything");
    var chosen = Import(collection, "甲/Orbs/Skin.ini");
    Check(chosen.Skin.Mode.Keys == 7 && chosen.Skin.Mode.Lanes[0] is { Tap: not null, Body: not null } &&
        chosen.Skin.Mode.Lanes[1].Tap == null && chosen.Installed.Single().Name.Contains("Orbs"),
        "preset uses the correct root without leaking sibling textures");
    Check(chosen.Skin.Mode.Lanes.All(l => l.Key != null && l.Pressed != l.Key), "shared key pair in key-count folder");
    using (var files = store.OpenSounds(chosen.Selection.Selected, default))
        Check(files.Paths.Count == 1, "preset uses its parent skin hit sounds");
    try { Import(collection, "甲/../乙/skin.ini"); throw new Exception("unlisted path accepted"); }
    catch (InvalidDataException) { }
    Check(chosen.Selection == store.Restore(), "a stale preset cannot change the current selection");
    session.RemoveCurrent(default);
    Check(Import(collection, "乙/skin.ini").Skin.Mode is { Keys: 4 } other && other.Lanes[1].Tap != null,
        "select second skin from the same archive");
    session.RemoveCurrent(default);

    var catalog = new SkinStore(Path.Combine(root, "lazer"), NoteThemeChecks.Decode,
        (_, key, token) =>
        {
            if (key == null) return (null, [("selected", "Name / with punctuation")]);
            Check(key == "selected", "catalog resolves the ID independently of the display name");
            string ini = Path.Combine(root, "preset.ini");
            File.WriteAllText(ini, "[Mania]\nKeys: 4\nNoteImage0L: old/body\nColumnWidth: 40");
            string image = Path.Combine(directory, "mania-note1.png");
            return (new YokkoNeko.Import.Skins.SkinSource("Catalog", [
                ("skin.ini", ini), ("Bar/skin.ini", ini), ("Bar/mania-note1.png", image),
                ("Bar/mania-note2.png", image), ("Bar/noteL.png", image), ("Bar/noteT.png", image)
            ], token), []);
        });
    var chooser = new SkinSession(catalog);
    Check(chooser.Import("client.realm", null, default).Choices.Single().Id == "selected", "lazer chooser");
    string client = Directory.CreateDirectory(Path.Combine(root, "client")).FullName;
    Directory.CreateDirectory(Path.Combine(client, "files"));
    File.WriteAllText(Path.Combine(client, "client_51.realm"), "");
    Check(chooser.Import(client, null, default).Choices.Single().Id == "selected", "versioned lazer directory");
    File.WriteAllText(Path.Combine(client, "client_52.realm"), "");
    try { chooser.Import(client, null, default); throw new Exception("ambiguous database opened"); }
    catch (InvalidDataException) { }
    var presets = chooser.Import("client.realm", "selected", default);
    Check(presets.Choices.SequenceEqual(new[] { ("selected/skin.ini", ""), ("selected/Bar/skin.ini", "Bar") })
        && catalog.List().Length == 0, "choose an embedded preset without early installation");
    var picked = chooser.Import("client.realm", "selected/Bar/skin.ini", default).View!;
    Check(picked.Skin.Mode.Lanes.All(l => l is { Tap: not null, Body: not null } && l.Tail != l.Tap),
        "common long note art from the selected replacement folder");
    var local = new SkinSession(catalog, (paths, token) => SkinBatch.Install(catalog,
        paths ?? [Path.Combine(root, "broken.osk"), "client.realm", collection], token));
    var batch = local.ImportLocal(default);
    Check(batch.ImportReport is { Added: 4, Duplicates: 1, Errors.Length: 1 } &&
        batch.Installed.Length == 5 && batch.Selection == picked.Selection && catalog.Restore() == picked.Selection,
        "batch continues past failures, expands archive and lazer presets, preserves selection");
    Check(local.ImportLocal(default).ImportReport is { Added: 0, Duplicates: 5, Errors.Length: 1 }
        && catalog.List().Length == 5, "repeat local import skips identical packages");
    Check(local.ImportLocal(default, [collection, collection]).ImportReport is
        { Added: 0, Duplicates: > 0, Errors.Length: 0 }, "dropped skins use only the requested paths");
    using (var cancelled = new CancellationTokenSource())
    {
        cancelled.Cancel();
        try { local.ImportLocal(cancelled.Token); throw new Exception("cancelled import continued"); }
        catch (OperationCanceledException) { }
    }
    chooser.RemoveCurrent(default);

    var repair = Directory.CreateDirectory(Path.Combine(root, "repair")).FullName;
    Directory.CreateDirectory(Path.Combine(repair, "keys"));
    Directory.CreateDirectory(Path.Combine(repair, "7k", "notes"));
    File.WriteAllText(Path.Combine(repair, "skin.ini"), "[Mania]\nKeys:7\nNoteImage0:original");
    File.WriteAllText(Path.Combine(repair, "skin-alt.ini"), """
        [Mania]
        Keys:7
        NoteImage0:missing
        NoteImage1:alternate
        KeyImage3:keys/key
        """);
    foreach (string stem in new[] { "original", "alternate", "keys/mania-note1H", "keys/mania-note2H",
        "keys/mania-note3H", "7k/notes/mania-note2", "7k/notes/mania-note1L" })
        File.WriteAllBytes(Path.Combine(repair, stem + ".png"), png);
    var repaired = Import(repair, "skin-alt.ini").Skin;
    string Asset(Sprite sprite) => repaired.ImageNames![sprite.Frames[0]];
    var fixedLanes = repaired.Mode.Lanes;
    Check(Asset(fixedLanes[0].Tap!) == "original.png" && Asset(fixedLanes[1].Tap!) == "alternate.png"
        && Asset(fixedLanes[1].Body!) == "7k/notes/mania-note1L.png"
        && Asset(fixedLanes[3].Tap!) == "keys/mania-note3H.png", "repair only missing 7K parts within one skin");
    session.RemoveCurrent(default);

    string variants = Directory.CreateDirectory(Path.Combine(root, "variants")).FullName;
    File.WriteAllText(Path.Combine(variants, "skin.ini"), "[General]\nName: Old\n[Mania]\nKeys:7\nColumnWidth:37");
    File.WriteAllText(Path.Combine(variants, "skin-1.ini"), "[Mania]\nKeys:4\nColumnStart:320\nColumnWidth:60");
    File.WriteAllText(Path.Combine(variants, "skinbar.ini"), "[Mania]\nKeys:7\nColumnWidth:54");
    File.WriteAllText(Path.Combine(variants, "4k.ini"), "ColumnWidth:66\nUpsideDown:1\nNoteImage0:Left\nKey0:S");
    File.WriteAllText(Path.Combine(variants, "credits.ini"), "Name: Unrelated");
    File.WriteAllBytes(Path.Combine(variants, "Left.png"), png);
    var extra = session.Import(variants, null, default).Choices;
    Check(extra.Length == 4 && extra[0] == ("skin.ini", "") && extra.Contains(("skinbar.ini", "skinbar.ini")),
        "named alternatives follow the primary skin and ignore credits");
    var four = Import(variants, "4k.ini");
    Check(four.Installed.Single() is { Name: "Old · 4k.ini", Keys.Length: 1 }
        && four.Skin.Mode is { Keys: 4, UpsideDown: true } && four.Skin.Mode.Lanes[0] is { Width: 66, Tap.Flip: true },
        "key-count snippet inherits metadata and only supplies its own layout");
    session.RemoveCurrent(default);
    Check(Import(variants, "skin-1.ini").Skin.Mode.ColumnStart == 320, "numbered alternate");
    session.RemoveCurrent(default);

    string dance = Directory.CreateDirectory(Path.Combine(root, "bundle", "NoteSkins", "dance", "Test")).FullName;
    string graphics = Directory.CreateDirectory(Path.Combine(root, "bundle", "Themes", "Test", "Graphics")).FullName;
    File.WriteAllText(Path.Combine(graphics, "..", "metrics.ini"), "[Global]");
    File.WriteAllBytes(Path.Combine(graphics, "ScreenGameplay lane cover.png"), png);
    File.WriteAllBytes(Path.Combine(graphics, "ScreenEvaluation background.jpg"), [0]);
    File.WriteAllText(Path.Combine(dance, "metrics.ini"), "[NoteDisplay]\nStopDrawingHoldBodyOffsetFromTail=-32");
    File.WriteAllText(Path.Combine(dance, "NoteSkin.lua"), """
        local t = {}
        t.ButtonRedir = { Left = "Down", Right = "Down" }
        t.Rotate = { Left = 90, Right = -90, Up = 180 }
        error("must never execute")
        """);
    File.WriteAllText(Path.Combine(dance, "Down Tap Note.redir"), "Circle");
    File.WriteAllText(Path.Combine(dance, "Down Go Receptor.sprite"),
        "[Sprite]\nTexture=_Pulse 3x1.png\nFrame0000=2\nDelay0000=0.25\nFrame0001=0\nDelay0001=0.5");
    File.WriteAllText(Path.Combine(dance, "Down Tap Explosion.lua"), """
        -- Frame=9, Delay=.3
        return Def.Sprite{ Texture="_Bright 2x2.png", Frames={{ Frame = 1, Delay = .1 }, {Frame=3;Delay=.25}}, Loop=false }
        """);
    File.WriteAllText(Path.Combine(dance, "Down Hold Explosion.lua"), """
        return Def.Sprite{ Texture="_Pulse 3x1.png", Frames=Sprite.LinearFrames(3, 1.5) }
        """);
    foreach (var name in new[] { "_Circle 1x8 (doubleres).png", "Down Hold Body Active.png",
        "Down Hold BottomCap Active.png", "_Pulse 3x1.png", "_Bright 2x2.png" })
        File.WriteAllBytes(Path.Combine(dance, name), png);
    string smzip = Path.Combine(root, "dance.smzip");
    ZipFile.CreateFromDirectory(Path.Combine(root, "bundle"), smzip, CompressionLevel.Fastest, true);
    var field = Import(smzip).Skin.Mode;
    Check(field.Top != null, "Etterna gameplay cover works despite broken results artwork");
    Check(field.Lanes[0].Key?.Animation is { } keyAnim && keyAnim.Cell(.249, true) == 2 &&
        keyAnim.Cell(.25, true) == 0 && keyAnim.Cell(.75, true) == 2 &&
        field.Lanes[0].Flash?.Animation is { } flash && flash.Cell(.05, false) == 1 && flash.Cell(.8, true) == 3 &&
        field.Lanes[0].Glow?.Animation?.Cell(1.1, true) == 2, "literal .sprite and Lua frame tables with nonuniform timing");
    Check(field is { Keys:4, BodyStop:-.5f } && field.Lanes[0].Tap is { Rows:8, Rotation:90 } &&
        field.Lanes[3].Tap!.Rotation == -90 && field.Lanes.All(l => l.ActiveBody != null && l.Key != null),
        "dance mapping, redir, metrics, animation grid");

    string kb = Directory.CreateDirectory(Path.Combine(root, "kb7")).FullName;
    File.WriteAllText(Path.Combine(kb, "metrics.ini"), "[Global]");
    File.WriteAllBytes(Path.Combine(kb, "_Key Tap Note 4x8.png"), png);
    File.WriteAllBytes(Path.Combine(kb, "_Space Tap Note 1x8.png"), png);
    field = Import(kb).Skin.Mode;
    Check(field.Keys == 7 && field.Lanes[0].Tap!.Columns == 4 && field.Lanes[3].Tap!.Columns == 1, "kb7");
    string bad = Path.Combine(root, "bad.zip");
    using (var zip = ZipFile.Open(bad, ZipArchiveMode.Create)) zip.CreateEntry("../skin.ini");
    try { Import(bad); throw new Exception("invalid archive accepted"); }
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
        192,192,3100,1,0
        """u8);
    Check(chart.Lane(0)[0].BeatColor == 0 && chart.Lane(0)[1].BeatColor == 1 &&
        chart.Lane(0)[2].BeatColor == 3, "beat rows across timing changes");
    // The imported bar grid is finite. Keep both expected measures inside the map.
    Check(chart.Timing.NextBar(0) == 100 && chart.Timing.NextBar(100) == 1800 &&
        chart.Timing.NextBar(1800) == 3000, "barline skips first measure and ignores SV");
    Check(chart.Timing.SamplePointAt(350) is { SampleSet: 2, Volume: 55 } &&
        chart.Lane(0)[2].Sample == new HitSample(8, 2, 3, 65), "hold hit sample and timing bank");
    var judge = new Judgement(chart);
    Check(judge.Apply(new(-100, 0, true)) == null && judge.Apply(new(-90, 0, false)) == null &&
        judge.Apply(new(100, 0, true)) != null && judge.Apply(new(100, 0, true)) == null,
        "only one sound for an accepted note");
    ExternalSkinChecks.Run(root, png);
    DynamicSkinChecks.Run(root, png);
    Console.WriteLine("Skin checks passed");
}
finally { Directory.Delete(root, recursive: true); }
