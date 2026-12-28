using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

internal static class ManiaKeyChecks
{
    public static void Run()
    {
        var folder = Directory.CreateTempSubdirectory("neko-mania-");
        try
        {
            var store = new ReplayStore(folder.FullName);
            for (int keys = 1; keys <= 20; keys++) Round(keys, store);
            var held = new KeyboardHolds();
            if (!held.Change(19, true, out _) || !held.Change(new AlternateKey(12, 99).Slot, true, out int lane)
                || lane != 12 || held.Down(0) || !held.Down(19) || !held.Down(12))
                throw new Exception("High binding slot aliased a primary key");
            Console.WriteLine("1K–20K mania import, chords, LN, rating, input slots and YNR roundtrips passed");
        }
        finally { folder.Delete(true); }
    }

    private static void Round(int keys, ReplayStore store)
    {
        var source = new StringBuilder($"""
            osu file format v14
            [General]
            Mode: 3
            [Difficulty]
            CircleSize:{keys}
            [TimingPoints]
            0,500,4,2,1,50,1,0
            [HitObjects]
            """).AppendLine();
        var events = new List<PlayInput>();
        for (int i = 0; i < keys; i++)
        {
            source.AppendLine($"{(2 * i + 1) * 256 / keys},192,500,1,0,0:0:0:0:");
            events.Add(new(500, i, true));
        }
        for (int i = 0; i < keys; i++) events.Add(new(540, i, false));
        source.AppendLine("511,192,1000,128,0,1500:0:0:0:0:");
        events.Add(new(1000, keys - 1, true));
        events.Add(new(1500, keys - 1, false));
        var chart = ChartReader.ReadMania(Encoding.UTF8.GetBytes(source.ToString()));
        var profile = JudgementProfile.Preset(JudgeStyle.OsuLazer);
        var inputs = events.ToArray();
        string id = store.Save("song", ChartFormat.OsuMania, keys, 0, profile, ManiaModSet.Empty, inputs);
        var replay = store.Open(id, "song", ChartFormat.OsuMania, keys).Replay;
        if (!replay.Inputs.SequenceEqual(inputs) || chart.Keys != keys ||
            !double.IsFinite(ChartDifficulty.Calculate(chart, ManiaModSet.Empty).Stars))
            throw new Exception($"Chart or recording mismatch at {keys}K");
        var judge = new Judgement(chart, profile: profile);
        foreach (var input in replay.Inputs) judge.Apply(input);
        judge.Advance(2000);
        if (judge.Result.Perfect != keys + 2 || judge.IsDown(keys - 1))
            throw new Exception($"Judgement mismatch at {keys}K: {judge.Result}");
    }
}
