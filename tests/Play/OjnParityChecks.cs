using System.Buffers.Binary;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Play;

// Local chart data only. No media loading, no playback or writes to the user's library.
internal static class OjnParityChecks
{
    public static void Run(string directory)
    {
        int files = 0, charts = 0, events = 0, probes = 0, warnings = 0;
        Console.WriteLine("chart,index,events,holds,all_cool_score,probes");
        foreach (string path in Directory.EnumerateFiles(directory, "*.ojn").Order())
        {
            var bytes = File.ReadAllBytes(path);
            var difficulties = ChartReader.ReadAll(bytes, ".ojn", warning: _ => warnings++, fileName: path);
            files++;
            for (int index = 0; index < 3; index++)
            {
                int count = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(40 + index * 4));
                if (count == 0) continue;
                string name = Path.GetFileName(path);
                var metadata = difficulties.Single(m => m.DifficultyIndex == index);
                var chart = ChartReader.ReadPlayable(bytes, ".ojn", index);
                var profile = new JudgementSelection().Request.Resolve(JudgementSource.From(metadata), null);
                var judge = new Judgement(chart, profile: profile);
                var inputs = ManiaBeatmapModTransformer.AutoInputs(chart, profile: profile);
                foreach (var input in inputs) judge.Apply(input);
                long groups = count / 25;
                long expected = count * 200L + 10 * (25 * groups * (groups - 1) / 2 + groups * (count % 25));
                if (judge.Total != count || judge.Result.Perfect != count || judge.O2?.Score != expected)
                    throw new Exception($"{name} #{index}: header {count}, total {judge.Total}, COOL {judge.Result.Perfect}, score {judge.O2?.Score}/{expected}");
                var replay = new PlayReplay(ChartFormat.O2Jam, "local", "", 7, profile, ManiaModSet.Empty, inputs, true);
                var result = new ReplayStudy(chart, replay).Evaluate(profile, 0);
                if (result.Result != judge.Result || result.O2?.Score != expected) throw new Exception("Replay divergence");
                int sampled = Probe(chart, profile);
                Console.WriteLine($"{name},{index},{count},{chart.NormalHolds},{expected},{sampled}");
                events += count;
                charts++;
                probes += sampled;
            }
        }
        if (charts == 0) throw new Exception("No playable OJN blocks");
        Console.WriteLine($"{files} files, {charts} charts, {events} judgements, {probes} grid probes, {warnings} warnings");
    }

    // Compare actual input processing against an independent position-domain
    // calculation (CXO2 RenderPositionJudgementStrategy). Isolate each target
    // so that adjacent jacks and pills cannot mask timing discrepancies.
    private static int Probe(PlayChart chart, JudgementProfile profile)
    {
        int checkedEdges = 0;
        for (int lane = 0; lane < chart.Keys; lane++)
        {
            var notes = chart.Lane(lane);
            for (int i = 0; i < notes.Length; i += Math.Max(1, notes.Length / 3))
            {
                var note = notes[i];
                var single = new PlayChart(7, [note], chart.Timing);
                Check(note.SourceStartMs, false);
                if (note.IsHold) Check(note.SourceEndMs, true);

                void Check(double target, bool tail)
                {
                    double tick = chart.Timing.PeriodAt(target) / 48;
                    int outer = tail ? 24 : 25;
                    foreach (int side in new[] { -1, 1 })
                    foreach (int boundary in new[] { 6, 18, outer })
                    foreach (double delta in new[] { -.01, .01 })
                    {
                        double at = target + side * (boundary + delta) * tick;
                        if (tail && at <= note.StartMs || !tail && at >= note.EndMs && note.IsHold) continue;
                        double gap = Math.Abs(chart.Timing.EffectBeat(at) - chart.Timing.EffectBeat(target)) * 48;
                        Grade expected = gap <= 6 ? Grade.Perfect : gap <= 18 ? Grade.Great : gap <= outer ? Grade.Good : Grade.Miss;
                        var trial = new Judgement(single, profile: profile);
                        if (tail) trial.Apply(new(note.StartMs, lane, true));
                        trial.Apply(new(at, lane, !tail));
                        if (trial.Result.Count == (tail ? 1 : 0)) trial.Advance(Math.Max(at, note.EndMs + 32000d));
                        if (trial.LastGrade != expected)
                            throw new Exception($"Grid: {gap:F5} ticks, tail={tail}, expected {expected}, got {trial.LastGrade}");
                        checkedEdges++;
                    }
                }
            }
        }
        return checkedEdges;
    }
}
