using YokkoNeko.Core.Play;
using YokkoNeko.Core.Skins;
using YokkoNeko.Import.Skins;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

internal static class DynamicSkinChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    public static void Run(string root, byte[] png)
    {
        var timing = new ChartTiming([new(100, 500), new(1100, 250), new(1350, -50),
            new(1600, 250) { Paused = true }, new(2100, 250), new(2350, 250) { BeatAtChange = 9.5 }]);
        Check(timing.EffectBeat(100) == 0 && timing.EffectBeat(1475) == 3.5 && timing.EffectBeat(2000) == 4
            && timing.EffectBeat(2225) == 4.5 && timing.EffectBeat(2475) == 10, "song beat across BPM, SV, stop and warp");
        var store = new SkinStore(Path.Combine(root, "dynamic"), (_, _) => new SkinPixels(1, 1, [new byte[4]]));
        var session = new SkinSession(store);
        string pack = Directory.CreateDirectory(Path.Combine(root, "dance", "Motion")).FullName;
        void Write(string name, string data) => File.WriteAllText(Path.Combine(pack, name), data);
        void Image(string name) => File.WriteAllBytes(Path.Combine(pack, name), png);
        Write("metrics.ini", "[ReceptorOverlay]\nPressCommand=zoom,1;linear,.4;zoom,2");
        Write("NoteSkin.lua", """
            local skin = ... or {}
            skin.Load = function()
                if Var "Element" ~= "Tap Note" then return end
                if Var "Button" == "Left" then return LoadActor("layers") end
                return LoadActor("gem")
            end
            return skin
            """);
        Write("layers.lua", """
            if io or os or require or load or debug or luanet then return end
            local frame = Def.ActorFrame{}
            frame.InitCommand=function(self)
                self:SetUpdateFunctionInterval(.05)
                self:SetUpdateFunction(function(host,dt)
                    local beat = GAMESTATE:GetSongPosition():GetSongBeat()
                    local child = host:GetChild("orbit")
                    child:xy(math.sin(beat*math.pi)*24,GAMESTATE:GetCurMusicSeconds()*8)
                    child:rotationz(child:GetParent():GetEffectDelta()*100)
                end)
            end
            frame.JudgmentMessageCommand=function(self,params)
                if params.TapNoteScore == "TapNoteScore_W2" then
                    self:GetChild("orbit"):zoom(1.5):diffuse(color("#00FF00"))
                    self:GetChild("bar"):stoptweening():x(0):linear(.25):x(20):queuecommand("Fade")
                end
            end
            for i=1,2 do
                local x = 4*i
                frame[i]=Def.Sprite{Name=i==1 and "orbit" or "other", Texture="_ring"..i, Frames=Sprite.LinearFrames(2,1),
                    InitCommand=function(self) self:x(x):effectclock("beat"):spin():effectmagnitude(0,0,90) end}
            end
            frame[3]=Def.Quad{Name="bar",InitCommand=function(self) self:zoomto(64,8) end,
                FadeCommand=function(self) self:diffusealpha(.25) end}
            return frame
            """);
        Image("_ring1 2x2.png");
        Image("_ring2 2x2.png");
        Write("Down Receptor.lua", """
            return Def.Sprite{Texture="_ring1", PressCommand=NOTESKIN:GetMetricA("ReceptorOverlay","PressCommand"),
                OnCommand=function(self) self:queuecommand("Breathe") end,
                BreatheCommand=function(self) self:y(0):linear(.5):y(10):linear(.5):y(0):queuecommand("Breathe") end,
                LiftCommand=cmd(linear,.2;diffusealpha,0)}
            """);
        Write("gem.lua", """
            return Def.Model{Meshes=NOTESKIN:GetPath("", "geo.txt"),Materials="material.txt",Bones="geo.txt",
              InitCommand=function(self) self:rotationx(10):spin():effectmagnitude(0,100,0) end}
            """);
        Write("geo.txt", """
            Meshes: 1
            "face" 0 0
            3
            0 -1 -1 0 0 1 0
            0 1 -1 0 1 1 0
            0 0 1 1 0.5 0 0
            1
            0 0 1
            1
            0 0 1 2 0 0 0 1
            Bones: 1
            "root"
            ""
            0 0 0 0 0 0 0
            0
            2
            0 0 0 0
            30 0 1 0
            """);
        Write("material.txt", """
            Materials: 1
            "jade"
            0 0 0 1
            .3 1 .8 1
            0 0 0 1
            0 0 0 1
            0
            1
            "scroll.ini"
            ""
            """);
        Image("jade.png");
        Write("scroll.ini", "[AnimatedTexture]\nFrame0000=jade.png\nDelay0000=.5\nTexVelocityX=.3");
        var view = session.Import(pack, null, default).View!;
        var mode = view.Skin.Mode;
        var first = mode.Lanes[0];
        Check(first.Tap?.Layers is { Length: 3 } && first.Tap.Layers[2].Quad, "Lua loader button branch, loop and Quad");
        var layer = first.Tap!.Layers![1];
        var output = new ActorOverride[mode.Scripts!.Slots];
        var tick = view.Skin.CreateActorUpdate!();
        var slot = first.Tap.Layers[0].ScriptSlot!.Value;
        tick(new(0, 0, 120, 0, 0, 0, 0), output);
        tick(new(.25, .5, 120, 1, 0, 2, 1), output);
        Check(output[slot] is { X: 24, Y: 2, ZoomX: 1.5f, RotationZ: 25, Red: 0, Green: 1 } &&
            output[first.Tap.Layers[2].ScriptSlot!.Value].ZoomY == .125f, "live child updates, song clock, delta and judgement message");
        tick(new(.26, .52, 120, 0, 0, 2, 1), output);
        Check(output[slot].Y == 2, "update interval");
        var bar = first.Tap.Layers[2].ScriptSlot!.Value;
        tick(new(.375, .75, 120, 0, 0, 2, 1), output);
        Check(output[bar].X == 10, "message tween on a child");
        tick(new(.5, 1, 120, 0, 0, 2, 1), output);
        Check(output[bar] is { X: 20, Alpha: .25f }, "queued live command after tween");
        tick(new(.01, .02, 120, 0, 0, 0, 0), output);
        Check(output[slot].ZoomX == null, "seek rebuilds callback state");
        Check(mode.Scripts.Programs.Length == 1, "only callback-bearing actors need a live program");
        using (var worker = new ActorPlayback(mode.Scripts.Slots, view.Skin.CreateActorUpdate))
        {
            Check(SpinWait.SpinUntil(() =>
            {
                worker.Submit(new(.25, .5, 120, 1, 0, 2, 1));
                var pose = ActorPose.Identity;
                worker.Apply(slot, ref pose);
                return pose.Scale.X == 1.5f && pose.Tint.X == 0;
            }, 1000), "published Lua pose from the presentation worker");
        }
        var loop = new LiveNoteSkin(new([], new(), [
            new("return Def.Quad{UpdateCommand=function(self) while true do end end}", "Left", "Tap Note", 0, 0, [[]]),
            new("return Def.Quad{UpdateCommand=function(self) self:y(14) end}", "Down", "Tap Note", 1, 1, [[]])
        ], 2));
        var poses = new ActorOverride[2];
        loop.Update(default, poses);
        loop.Update(new(.1, .2, 120, 0, 0, 0, 0), poses);
        Check(poses[0] == default && poses[1].Y == 14, "runaway callback isolation");
        var sample = ActorPose.Sample(layer.Commands!, 1, .5, ActorEvent.Init, 0);
        Check(sample is { Offset.X: 8, Rotation.Z: 45 } && layer.CellAt(.55, 1, true) == 3, "Lua closure, beat effect and frames");
        Check(ActorPose.Sample(first.Key!.Commands!, 0, 0, ActorEvent.Press, .2).Scale.X == 1.5f &&
            ActorPose.Sample(first.Key.Commands!, 1.25, 0, ActorEvent.Init, 0).Offset.Y == 5 &&
            Math.Abs(ActorPose.Sample(first.Key.Commands!, 0, 0, ActorEvent.Lift, .1).Tint.W - .5f) < .001,
            "metric and cmd press/lift timelines");
        Check(mode.Models is [{ Parts: [{ Texture.SpeedX: .3f, Indices.Length: 6 }], Bones.Length: 1, Duration: 30 }]
            && mode.Lanes[1].Tap?.Model == 0 && view.Skin.Images.Count == 3, "shared textured mesh with animated bone");
        Check(ActorPose.Sample(mode.Lanes[1].Tap!.Commands!, .5, 0, ActorEvent.Init, 0).Rotation.Y == 50, "model rotation");
        Write("Down Tap Note.lua", "while true do end");
        Write("NoteSkin.lua", "return os.execute('invalid')");
        Image("Down Tap Note.png");
        Check(session.Import(pack, null, default).View!.Skin.Mode.Lanes[0].Tap != null, "invalid or runaway Lua falls back");
        pack = Directory.CreateDirectory(Path.Combine(root, "V2")).FullName;
        Write("skin.yml", """
            FormatVersion: 2
            Metadata: {Name: Night, Author: Tester}
            Shared:
              Brand: {AccentColor: '#AA00FF'}
            Screens:
              Main:
                Logo: {Image: icon.png, Scale: 0.8}
                Background: {Type: Image, Image: {Path: wall.png, Fit: Cover}}
                Actions: {TextColor: '#BECDEF80', FourColumnBreakpoint: 1260}
              Selection:
                Layout: {LeftPanelWidth: 520, ContentGap: 24}
                List: {ShowBanners: false, Gap: -10}
                Background:
                  Type: Gradient
                  Gradient:
                    AngleDegrees: 120
                    Stops:
                      - {Position: 0, Color: '#001122'}
                      - {Position: 1, Color: '#ABCDEF'}
                Mapset: {TextColor: '#CCDDEE', SelectedBackgroundColor: '#D0D0D0'}
              Options:
                Layout: {Width: 1340, SidebarWidth: 300}
              Results:
                Title: {FontSize: 38}
                Background: {Type: SolidColor, SolidColor: '#333333'}
            """);
        Image("ICON.PNG");
        Image("wall.png");
        var menu = session.Import(Path.Combine(pack, "skin.yml"), null, default).View!;
        Check(menu.Skin.Mode.InterfaceOnly && menu.Installed.Any(i => i is { Name: "Night", Author: "Tester", Format: "Quaver" }
            && i.Keys.SequenceEqual([4, 7])), "V2-only skin and metadata");
        var theme = menu.Skin.Mode.Menus!.Theme!;
        Check(theme is { LogoScale: .8f, Home.Fit: "cover", Selection.Stops.Length: 2, Selection.Angle: 120,
            Accent: 0xAA00FFFF, Text: 0xBECDEF80, RowText: 0xCCDDEEFF, Results.Stops.Length: 1 }, "V2 screen styles");
        Write("skin.ini", "[4K]\nColumnSize=60");
        Directory.CreateDirectory(Path.Combine(pack, "4k/HitObjects"));
        Image("4k/HitObjects/note-hitobject-1.png");
        Check(session.Import(pack, null, default).View!.Skin.Mode is { InterfaceOnly: false, Menus.Theme: not null }, "V1+V2 combined");
        Directory.Delete(pack, true);
        var restored = session.PrepareMenu(default)!;
        Check(restored.Images.Count == 2, "V2 menu art persists after source removal");
        var pages = restored.Mode.Menus!.Theme!.Pages!;
        Check(pages.Main["Actions.FourColumnBreakpoint"] == 1260 && pages.Selection["Layout.LeftPanelWidth"] == 520
            && pages.Selection["List.ShowBanners"] == 0 && pages.Selection["List.Gap"] == 0
            && pages.Options["Layout.SidebarWidth"] == 300 && pages.ResultTitleSize == 38, "V2 page layouts and bounds persist");
    }
}
