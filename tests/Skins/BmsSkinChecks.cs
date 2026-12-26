using System.Buffers.Binary;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

internal static class BmsSkinChecks
{
    private static void Require(bool valid, string label)
    {
        if (!valid) throw new Exception("BMS skin / " + label);
    }

    public static void Run(string root)
    {
        var store = new SkinStore(Path.Combine(root, "bms"), (bytes, _) =>
        {
            int w = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
            int h = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
            // Only the note and beam sheets are sliced by the loader.
            return new(w, h, [w is 324 or 216 or 512 or 256 ? new byte[4 * w * h] : []]);
        });
        var session = new SkinSession(store);
        var original = new SkinSelection(Guid.NewGuid(), Guid.NewGuid(), 7, .2f);
        store.Save(original);
        static PlayChart Chart(BmsLayout bms, BmsHoldMode mode = default) =>
            new(bms.Lanes, [new(0, 0, 500)], bms: bms) { HoldMode = mode };
        foreach (int keys in new[] { 4, 5, 7, 9, 10, 14 })
        foreach (bool manual in new[] { false, true })
        {
            if (keys == 9 && manual) continue;
            var bms = new BmsLayout(keys, manual);
            var chart = Chart(bms);
            var skin = session.PrepareRound(chart, default).Skin!;
            var lanes = skin.Mode.Lanes;
            Require(skin.PackageId == Guid.Empty && skin.Bms is AerialArtwork && skin.Bms.Beams.Length == chart.Keys &&
                lanes.Length == chart.Keys && session.RoundChoices(chart).Selected == store.BmsThemes[0].Id &&
                skin.Mode.ColumnStart == null,
                bms.Label);
            for (int i = 0; i < lanes.Length; i++)
            {
                var lane = lanes[i];
                Require(lane is { Tap: not null, Body: not null, Head: not null, Tail: not null,
                    ActiveBody.Rows: 96, ActiveBody.Fps: 120 }, "aerial note set");
                int expected = bms.IsScratch(i) ? 100 : ((i - bms.FirstKey) % bms.Width & 1) == 0 ? 60 : 40;
                Require(skin.Images[lane.Tap!.Frames[0]].Width == expected &&
                    skin.Images[skin.Bms!.Beams[i].Frames[0]].Width == expected, "column mapping");
            }
        }
        var dp = Chart(new(14, true), BmsHoldMode.HellCharge);
        var deck = session.SelectRound(dp, store.BmsThemes[1].Id, default).Skin!;
        Require(deck.Bms is GenericArtwork && deck.Mode.Lanes[0] is { ActiveBody.Rows: 2, Flash.Animation.Cells.Length: 16 }
            && deck.Images[deck.Mode.Lanes[0].Body!.Frames[0]].Height == 18, "GenericTheme hell charge");
        session = new SkinSession(store);
        Require(session.PrepareRound(dp, default).Skin?.Bms is GenericArtwork, "restore alternative");
        Require(session.SelectRound(dp, Guid.Empty, default).Skin == null, "classic switch");
        session = new SkinSession(store);
        Require(session.PrepareRound(dp, default).Skin == null &&
            session.PrepareRound(Chart(new(7, true, true)), default).Skin?.Bms != null, "restore by group");
        Require(session.SelectRound(dp, store.BmsThemes[0].Id, default).Skin?.Mode.Keys == 16 &&
            store.Restore() with { Bms = default } == original, "restore bundled without menu changes");
        try
        {
            session.SelectRound(dp, Guid.Empty, new CancellationToken(true));
            throw new Exception("cancelled selection accepted");
        }
        catch (OperationCanceledException) { }
        Require(session.RoundChoices(dp).Selected == store.BmsThemes[0].Id, "cancel leaves selection intact");
    }
}
