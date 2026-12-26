using System.IO.Compression;
using System.Text;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

internal static class ExternalSkinChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
    }

    public static void Run(string root, byte[] png)
    {
        var store = new SkinStore(Path.Combine(root, "external"), (_, _) => new SkinPixels(1, 1, [new byte[4]]));
        var session = new SkinSession(store);
        string qs = Path.Combine(root, "bundle.QS");
        using (var zip = ZipFile.Open(qs, ZipArchiveMode.Create))
        {
            void Add(string path, string? contents = null)
            {
                using var output = zip.CreateEntry("Nested/" + path).Open();
                output.Write(contents == null ? png : Encoding.UTF8.GetBytes(contents));
            }
            Add("SKIN.ini", """
                [General]
                Name = Pulse
                Author = Fixture
                UseSkinBackgrounds = True
                [4K]
                ColumnSize = 80
                NotePadding = 4
                ReceptorPosOffsetY = 8
                HitPosOffsetY = 64
                ColumnColor1 = 12,34,56
                UseHitObjectSheet = True
                ColorObjectsBySnapDistance = True
                RotateHitObjectsByColumn = True
                HitObjectRotations = 90,0,180,270
                ReceptorsOverHitObjects = False
                DrawLongNoteEnd = False
                HitLightingFps = 20
                [SHAREDK]
                ColumnSize = 64
                ColorObjectsBySnapDistance = True
                [7K]
                UseFallback = True
                HitObjectFallbacks = 1,2,1,2,1,2,1
                """);
            Add("4k/HitObjects/note-hitobject-sheet@9x1.png");
            Add("4k/HitObjects/note-holdobject-sheet@3x3.png");
            Add("4k/HitObjects/note-mine-sheet@9x1.png");
            Add("4k/Lighting/hitlighting@2x3.png");
            Add("4k/Stage/stage-bgmask.png");
            Add("4k/Stage/stage-timingbar.png");
            Add("4k/LaneCover/cover-top.png");
            for (int i = 1; i <= 4; i++)
            {
                Add($"4k/Receptors/receptor-up-{i}.png");
                Add($"4k/Receptors/receptor-down-{i}.png");
                Add($"4k/HitObjects/note-holdbody-{i}.png");
                Add($"4k/HitObjects/note-holdend-{i}.png");
            }
            Add("SharedK/HitObjects/note-hitobject-1.png");
            Add("SharedK/HitObjects/note-hitobject-2.png");
            Add("SharedK/HitObjects/note-hitobject-2-3rd.png");
            Add("SharedK/HitObjects/note-holdbody-1.png");
            Add("SharedK/HitObjects/note-holdend-1.png");
            Add("Keys7/HitObjects/note-hitobject-4.png");
            Add("Judgements/judge-marv@2x3.png");
            Add("Backgrounds/first.jpg");
            Add("Health/health-background.png");
            Add("Health/health-foreground.png");
            Add("Pause/pause-background.png");
            for (int i = 0; i < 10; i++) Add($"Numbers/combo-{i}.png");
            Add("SFX/sound-hit.wav", "hit");
            Add("SFX/sound-back.ogg", "back");
        }
        var view = session.Import(qs, null, default).View!;
        var info = view.Installed.Single();
        Check(info is { Format: "Quaver", Name: "Pulse", Author: "Fixture", Keys: [4, 7] }, "Quaver QS metadata");
        var four = view.Skin.Mode;
        var lane = four.Lanes[0];
        Check(four is { KeysUnderNotes: true, Stage: { HitOffset: 40, ReceptorInset: 5, HideTail: true,
            TimingLine: not null, Mask: not null, TopCover: not null }, Hud.Combo: not null, Menus.Pause: not null,
            Hud.Gauge: { Back: not null, Fill: not null }, Menus.Background: not null } &&
            session.PrepareMenu(default)?.Images.Count == 1 &&
            four.Ratings![0] is { Rows: 2, Columns: 3 } &&
            lane is { Width: 50, Gap: 2.5f, LightColor: 0x0c2238ff, Tail: null, Special.Mine: not null } &&
            four.Lanes.All(l => l.Tap != null && l.Body != null && l.Key != null && l.Key != l.Pressed),
            "Quaver stage, hold, HUD and receptors");
        Check(lane.Tap is { Rows: 9, Columns: 1, Rotation: 90 } && lane.Tap.CellAt(.2, 8, true) == 8 &&
            lane.Head!.CellAt(.3, 4, true) == 4 && lane.Flash!.CellAt(.2, 0, false) == 4 &&
            lane.Flash.CellAt(1, 0, false) == 5, "snap atlas and timed lighting are independent");
        using (var sounds = store.OpenSounds(info.Id, default))
        using (var menu = store.OpenSounds(info.Id, default, true))
            Check(sounds.Paths.Keys.SequenceEqual([0]) && menu.Paths.Keys.SequenceEqual([SkinSoundBank.MenuStart + 1]),
                "Quaver sound slot mapping");
        File.Delete(qs);
        var chart = new PlayChart(7, [new Note(0, 0, 500)]);
        var seven = session.SelectRound(chart, info.Id, default).Skin!.Mode;
        var notes = seven.Lanes;
        Check(notes.All(l => l is { Width: 40, Tap: not null, Body: not null, Tail: not null }) &&
            notes[1].Tap!.ImageAt(0, 2, true) != notes[1].Tap!.ImageAt(0, 3, true) &&
            notes[1].Tap!.Frames[0] == notes[5].Tap!.Frames[0] &&
            notes[1].Tap!.Frames[0] != notes[3].Tap!.Frames[0], "SharedK mappings and lane override");
        Check(new SkinSession(store).RoundChoices(chart).Selected == info.Id, "Quaver restore after source removal");

        string pack = Path.Combine(root, "mix");
        void Write(string name, string? text = null)
        {
            string file = Path.Combine(pack, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, text == null ? png : Encoding.UTF8.GetBytes(text));
        }
        Write("NoteSkins/dance/Base/metrics.ini", "[NoteDisplay]\nStopDrawingHoldBodyOffsetFromTail=-16");
        Write("NoteSkins/dance/Base/NoteSkin.lua", "t.Rotate={ Left=90, Right=-90 }");
        Write("NoteSkins/dance/Base/_Down Tap Note 1x8.png");
        Write("NoteSkins/dance/Base/Down Hold Body Active.png");
        Write("NoteSkins/dance/Base/Down Roll Body Active.png");
        Write("NoteSkins/dance/Base/Down Tap Lift.lua", "Texture='art/lift.png'");
        Write("NoteSkins/dance/Base/art/lift.png");
        Write("NoteSkins/dance/Base/Down Go Receptor.redir", "Unknown");
        Write("NoteSkins/dance/Base/Down Tap Mine 8x1.png");
        Write("NoteSkins/dance/Pulse/metrics.ini", "[Global]\nFallbackNoteSkin=bAse\nAuthor=Tester");
        Write("NoteSkins/dance/Pulse/_Down Tap Note 1x9.png");
        Write("NoteSkins/dance/Pulse/Down Go Receptor 2x1.png");
        Write("NoteSkins/dance/Pulse/Down Receptor.lua",
            "Texture=NOTESKIN:GetPath('_down','go receptor'),Frame0000=0,Delay0000=.1,Frame0001=1,Delay0001=.2");
        Write("NoteSkins/kb7/Bars/metrics.ini", "[Global]\nFallbackNoteSkin=Bars");
        Write("NoteSkins/kb7/Bars/NoteSkin.lua", "t.ButtonRedirs={ Left='Bar', Key1='Bar' }\nerror('no execution')");
        Write("NoteSkins/kb7/Bars/Bar Tap Note.lua", "Texture=NOTESKIN:GetPath('_bar','tap note'), Frames=Sprite.LinearFrames(4,1)");
        Write("NoteSkins/kb7/Bars/_Bar Tap Note 4x8.png");
        Write("NoteSkins/kb7/Bars/Bar Hold Body active.png");
        Write("NoteSkins/common/common/metrics.ini", "[Global]");
        Write("NoteSkins/common/common/Fallback Tap Note.png");
        Write("Other/skin.ini", "[4K]\nColumnSize=96");
        Write("Other/4k/HitObjects/note-hitobject-1.png");
        Write("Mania/skin.ini", "[Mania]\nKeys:4\nColumnWidth:40");
        var choices = session.Import(pack, null, default).Choices;
        Check(choices.Length == 5 && choices.Count(c => c.Label.StartsWith("[Etterna]")) == 3 &&
            choices.Count(c => c.Label.StartsWith("[Quaver]")) == 1, "mixed collection and one entry per NoteSkin");
        var dance = session.Import(pack, "NoteSkins/dance/Pulse/metrics.ini", default).View!;
        Check(dance.Skin.Mode is { Keys: 4, BodyStop: -.25f } && dance.Skin.Mode.Lanes.All(l => l is
            { Tap.Rows: 9, ActiveBody: not null, Special: { Mine: not null, Lift: not null, RollBody: not null } }
            && l.Key?.CellAt(.12, 0, true) == 1) &&
            dance.Installed.Any(i => i is { Name: "Pulse", Author: "Tester", Format: "Etterna" }), "Etterna override and inheritance");
        var bars = session.Import(pack, "NoteSkins/kb7/Bars/metrics.ini", default).View!.Skin.Mode;
        Check(bars.Keys == 7 && bars.Lanes.All(l => l.Tap!.CellAt(.51, 3, true) == 14 && l.Body != null),
            "kb7 aliases, cyclic fallback and animated beat rows");
        var partial = session.Import(Path.Combine(pack, "Other/skin.ini"), null, default).View!;
        Check(partial.Notice == SkinNotice.MissingNotes && partial.Skin.Mode.Keys == 4 &&
            partial.Skin.Mode.Lanes[1].Tap == null, "missing Quaver lanes stay local");
        var batch = SkinBatch.Install(store, [pack], default);
        Check(batch is { Added: 2, Duplicates: 3, Errors.Length: 0 }, "batch mixed collection");
    }
}
