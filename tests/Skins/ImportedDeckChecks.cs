using System.IO.Compression;
using System.Text;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

internal static class ImportedDeckChecks
{
    private static void Check(bool valid, string label)
    {
        if (!valid) throw new Exception("BMS import / " + label);
    }

    public static void Run(string root, byte[] png)
    {
        var folder = Path.Combine(root, "arcade");
        Directory.CreateDirectory(folder);
        var store = new SkinStore(Path.Combine(root, "installed-decks"), _ =>
        {
            // Deliberately split the test sheet across two texture strips.
            var rgba = new byte[16 * 8 * 4];
            for (int i = 0; i < 16 * 8; ++i) rgba[i * 4] = (byte)i;
            return new(16, 8, [rgba[..256], rgba[256..]]);
        });
        var session = new SkinSession(store);
        var original = new SkinSelection(Guid.NewGuid(), Guid.NewGuid(), 7, .2f);
        store.Save(original);
        Check(session.SwitchMode(0, default) is { OnDeckPage: true, Installed.Length: 3, Skin.Mode.Keys: 8 },
            "BMS browser defaults to 7K+1S");
        var lr2 = Path.Combine(folder, "play.zip");
        using (var archive = ZipFile.Open(lr2, ZipArchiveMode.Create))
        {
            void Add(string name, byte[] data)
            {
                using var stream = archive.CreateEntry(name).Open();
                stream.Write(data);
            }
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            Add("Fixture/Play.lr2skin", Encoding.GetEncoding(932).GetBytes("""
                #INFORMATION,0,テスト,Player
                #RESOLUTION,1
                #IMAGE,Missing.png
                #IMAGE,LR2files\Theme\Fixture\keys.png
                #CUSTOMOPTION,Deck,900,A,B
                #IF,900
                #INCLUDE,parts/notes.csv
                #ELSE
                #SRC_NOTE,0,1,0,0,1,1,1,1,0
                #ENDIF
                #DST_BGA,0,0,600,100,600,450
                """));
            Add("Fixture/Parts/Notes.csv", """
                #SRC_NOTE,0,1,0,2,8,4,2,1,100
                #SRC_NOTE,1,1,8,1,4,2,1,1,0
                #SRC_LN_START,1,1,3,0,2,2,1,1,0
                #SRC_LN_BODY,1,1,4,0,2,2,1,1,0
                #SRC_HCN_BODY_ACTIVE,1,1,7,0,2,2,1,1,0
                #DST_NOTE,0,0,45,586,84,14
                """u8.ToArray());
            Add("Fixture/keys.PNG", png);
        }
        var view = session.Import(lr2, null, default).View!;
        var imported = view.Skin;
        var first = imported.Mode.Lanes[0].Tap!;
        var scratch = imported.Images[first.Frames[0]];
        Check(view.Installed.Last().Name == "テスト" && view.OnDeckPage && first is { Columns: 2, Fps: 20 } &&
            scratch is { Width: 8, Height: 4 } && scratch.Strips[0][0] == 32 && scratch.Strips[0][96] == 80 &&
            imported.Mode.HitPosition == 400 && imported.Bms is OrbitArtwork { Screen.Width: > .46f },
            "Shift-JIS, include, conditional, sheet, timing, BGA");
        File.Delete(lr2);
        var noScratch = new SkinTarget(7, new(7, true, true), BmsHoldMode.HellCharge);
        var automatic = session.PrepareRound(noScratch, default).Skin!;
        Check(automatic.Id == imported.Id && automatic.Mode.Keys == 7 &&
              automatic.Images[automatic.Mode.Lanes[0].ActiveBody!.Frames[0]].Strips[0][0] == 7, "HCN, auto scratch");
        var dual = Path.Combine(folder, "DP.json");
        File.WriteAllBytes(Path.Combine(folder, "tile.png"), png);
        File.WriteAllText(dual, """
            {"type":2,"name":"Duo","author":"Fixture","w":1280,"h":720,
             "source":[{"id":5,"path":"tile.png"}],
             "image":[{"id":"a","src":5,"x":1,"y":0,"w":3,"h":1},
                      {"id":"b","src":5,"x":6,"y":0,"w":4,"h":2},
                      {"id":"c","src":5,"x":12,"y":0,"w":4,"h":4}],
             "note":{"note":["a","a","a","a","a","a","a","b","a","a","a","a","a","a","a","c"],
                     "mine":["c"],"dst":[{"x":60,"y":120,"w":42,"h":600}]},
             "bga":{"id":"video"},"destination":[{"id":"video","dst":[{"x":720,"y":120,"w":540,"h":480}]}]}
            """);
        var dp = session.Import(dual, null, default).View!.Skin;
        int At(int i) => dp.Images[dp.Mode.Lanes[i].Tap!.Frames[0]].Strips[0][0];
        Check(dp.Mode.Keys == 16 && At(0) == 6 && At(1) == 1 && At(8) == 1 && At(15) == 12 &&
            dp.Mode.Lanes[1].Special?.Mine != null && dp.Bms is OrbitArtwork { Screen.Y: > .16f and < .17f },
            "JSON lane order, scratch sides, mine, screen orientation");
        File.Delete(dual);
        File.Delete(Path.Combine(folder, "tile.png"));
        session = new SkinSession(store);
        var single = new SkinTarget(8, new(7, true));
        var pairs = new SkinTarget(16, new(14, true));
        Check(session.PrepareRound(single, default).Skin?.Id == imported.Id &&
            session.PrepareRound(pairs, default).Skin?.Id == dp.Id &&
            session.RoundChoices(pairs).Items is [_, _, _, { Format: "beatoraja" }] &&
            session.RoundChoices(new(7, new(5, false))).Items.Length == 3 &&
            session.RoundChoices(new(7)).Items.SequenceEqual(store.NoteThemes), "reopen private copies and filter by layout");
        Check(session.SwitchMode(0, default).Skin.Id == dp.Id &&
            session.RemoveCurrent(default).Skin.Id == store.BmsThemes[0].Id &&
            session.PrepareRound(single, default).Skin?.Id == imported.Id &&
            store.Restore() with { Bms = default } == original, "remove only the selected deck");
        File.WriteAllText(Path.Combine(folder, "loop.lr2skin"), "#INFORMATION,0,loop\n#INCLUDE,loop.lr2skin");
        try
        {
            session.Import(folder, null, default);
            throw new Exception("Recursive LR2 include was accepted");
        }
        catch (InvalidDataException) { }
        Check(store.List().Length == 1, "invalid import leaves no package");
        var lua = Path.Combine(folder, "pop.luaskin");
        File.WriteAllBytes(Path.Combine(folder, "tile.png"), png);
        File.WriteAllText(lua, """
            local skin = {type=4, name="Nine", w=1280, h=720, note={note={}}}
            skin.source = {{id="s", path="tile.png"}}
            skin.image = {{id="key", src="s", x=4, y=2, w=4, h=2}}
            for i=1,9 do table.insert(skin.note.note, "key") end
            return skin
            """);
        var nine = session.Import(lua, null, default).View!.Skin;
        Check(nine.Mode.Keys == 9 && nine.Mode.Lanes.All(l => l.Tap == nine.Mode.Lanes[0].Tap) &&
            nine.Images[nine.Mode.Lanes[0].Tap!.Frames[0]].Strips[0][0] == 36, "Lua table projection");
        foreach (var invalid in new[] { "local note = io.open('missing')", "local note = {} while true do end",
                     "local s = {} s.note = s return s" })
        {
            File.WriteAllText(lua, invalid);
            try
            {
                session.Import(lua, null, default);
                throw new Exception("Unsupported Lua was accepted");
            }
            catch (InvalidDataException) { }
        }
        string corrupt = Path.Combine(root, "installed-decks", $"{nine.Id:N}.skin");
        using (var zip = ZipFile.Open(corrupt, ZipArchiveMode.Update)) zip.GetEntry("0")!.Delete();
        session = new SkinSession(store);
        Check(session.PrepareRound(new(9, new(9, false)), default).Skin is { Bms: OrbitArtwork, Mode.Keys: 9 } &&
              session.SwitchMode(0, default).Notice == SkinNotice.RestoredDefault &&
              session.PrepareRound(single, default).Skin?.Id == imported.Id, "isolated damaged deck recovery");
    }
}
