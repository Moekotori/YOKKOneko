using System.Buffers.Binary;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

internal static class NoteThemeChecks
{
    public static SkinPixels Decode(byte[] bytes)
    {
        if (bytes.Length < 24 || !bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            return new(1, 1, [new byte[4]]);
        int w = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
        int h = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
        return new(w, h, [new byte[checked(w * h * 4)]]);
    }

    public static void Run(string root)
    {
        var store = new SkinStore(Path.Combine(root, "notes"), Decode);
        var session = new SkinSession(store);
        var view = session.Open(default);
        var themes = session.BrowserChoices(view);
        if (!themes.Select(t => t.Name).SequenceEqual(["Frost Brick", "Soda Dot", "Lilac Arrow"]) ||
            view.Skin.Id != themes[0].Id || view.Installed.Length != 0 || view.Selection.ManualSeven ||
            !view.Skin.Mode.SolidLanes || view.Skin.Mode.Lanes.Any(l => l.Color != 0x000000ff))
            throw new Exception("Fresh profiles must start with Frost Brick and no imported skins");
        foreach (int keys in new[] { 4, 7 })
        {
            var choices = session.RoundChoices(new(keys));
            if (!choices.Items.SequenceEqual(themes) || choices.Selected != themes[0].Id ||
                session.PrepareRound(new(keys), default).Skin?.Id != themes[0].Id)
                throw new Exception($"Missing default brick skin for {keys}K");
            foreach (var theme in themes)
            {
                var skin = session.PreviewHud(new(keys), theme.Id, default).Skin!;
                if (skin.Id != theme.Id || skin.PackageId != Guid.Empty || skin.Mode.Keys != keys ||
                    skin.Mode.UpsideDown || !skin.Mode.Centered || !skin.Mode.SolidLanes ||
                    skin.Mode.Lanes.Any(l => l is not { Color: 0x000000ff, Key: not null, Pressed: not null, Tap: not null,
                        Body: not null, ActiveBody: not null, Tail: not null, ActiveTail: not null }))
                    throw new Exception($"Incomplete {theme.Name} {keys}K");
                if (theme.Name == "Frost Brick")
                {
                    var lane = skin.Mode.Lanes[0];
                    var tap = skin.Images[lane.Tap!.Frames[0]];
                    if (skin.Mode.HeightScale != 0 || tap.Height * 20 != tap.Width * 7)
                        throw new Exception($"Frost {keys}K must scale bar height with the column width");
                }
                if (theme.Name == "Lilac Arrow")
                {
                    var lanes = skin.Mode.Lanes;
                    float[] turns = keys == 4 ? [-90, 0, 180, 90] : [-90, 0, 180, 0, 0, 90, 90];
                    if (!lanes.Select(l => l.Tap!.Rotation).SequenceEqual(turns) ||
                        lanes.Any(l => l.Tap is not { BeatColors: false, Rows: 1 } ||
                            l.Head?.Rotation != l.Tap.Rotation || l.Key!.Rotation != l.Tap.Rotation ||
                            l.Pressed!.Rotation != l.Tap.Rotation || l.Head.Frames[0] == l.Tap.Frames[0]))
                        throw new Exception($"Arrow {keys}K note and receptor mismatch");
                    var taps = lanes.Select(l => l.Tap!.Frames[0]).ToArray();
                    if (!taps.SequenceEqual(taps.Reverse()) || taps[0] == taps[1] ||
                        taps.Distinct().Count() != (keys == 4 ? 2 : 3))
                        throw new Exception($"Arrow {keys}K lane colours and shapes");
                }
            }
        }
        session.Select(themes[2].Id, default);
        try
        {
            session.RemoveCurrent(default);
            throw new Exception("Removed a bundled skin");
        }
        catch (InvalidOperationException e) when (e.Message == "issue.skin.builtin") { }
        session.SwitchMode(7, default);
        session.Select(themes[1].Id, default);
        var restored = new SkinSession(store);
        if (restored.PrepareRound(new(4), default).Skin?.Id != themes[2].Id ||
            restored.PrepareRound(new(7), default).Skin?.Id != themes[1].Id || store.List().Length != 0)
            throw new Exception("Bundled skins must restore independently without installing packages");
        store.Save(new(Guid.NewGuid(), Guid.Empty));
        var missing = new SkinSession(store);
        if (missing.PrepareRound(new(4), default).Skin?.Id != themes[0].Id ||
            missing.Open(default) is not { Notice: SkinNotice.RestoredDefault } recovered ||
            recovered.Selection.Four != themes[0].Id || missing.PrepareRound(new(7), default).Skin?.Id != themes[0].Id)
            throw new Exception("Recover missing packages and retired stages to Frost Brick");
        var legacy = new SkinSelection(Guid.Empty, themes[2].Id, Cut: .45f) { ManualSeven = true };
        store.Save(legacy);
        if (store.Restore() != legacy with { Four = themes[0].Id })
            throw new Exception("Migrating 4K must preserve 7K and display settings");
    }
}
