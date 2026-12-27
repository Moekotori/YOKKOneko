#if DEBUG
using System;
using System.Collections.Generic;
using Godot;
using YokkoNeko.Bridge;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using Dictionary = Godot.Collections.Dictionary;

namespace YokkoNeko.Dev;

// A fixed synthetic performance, evaluated offline by the real judge. No song
// library, transport, history writes or manually copied windows and weights.
public partial class ResultSample : RefCounted
{
    public string[] Styles() => Enum.GetNames<JudgeStyle>();

    public Dictionary Play(string style) => Simulate(Enum.Parse<JudgeStyle>(style), false);
    public Dictionary Replay() => Simulate(JudgeStyle.Etterna, true);

    private static Dictionary Simulate(JudgeStyle style, bool replay)
    {
        var profile = JudgementProfile.Preset(style);
        var mods = replay ? new ManiaModSet([ManiaModId.DoubleTime], fixedRateSpeedChange: 1.25) : ManiaModSet.Empty;
        int keys = replay ? 4 : 7;
        var notes = new List<Note>();
        // A premature press, counted separately by BMS. The 4K replay also
        // includes early releases and both triggered and avoided mines.
        var inputs = new List<PlayInput> { new(660, 0, true), new(710, 0, false) };
        var random = new Random(71);
        for (int i = 0; i < 1512; i++)
        {
            int lane = i % keys, time = 1000 + i * (replay ? 150 : 100);
            if (replay && i % 75 == 20)
            {
                notes.Add(new(lane, time, time) { Kind = NoteKind.Mine });
                if (i < 200)
                {
                    inputs.Add(new(time - 10, lane, true));
                    inputs.Add(new(time + 20, lane, false));
                }
                continue;
            }
            int duration = i % 13 != 2 ? 0 : replay ? 440 : 360;
            notes.Add(new(lane, time, time + duration));
            if (i % 548 == 341) continue;
            double error = (random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 30 - 2;
            if (i % 113 == 22) error -= 61;
            if (i % 347 == 145) error += 101;
            if (i % 904 == 523) error -= 130;
            inputs.Add(new(time + error, lane, true));
            inputs.Add(new(time + (duration == 0 || replay && i < 50 ? 46 : duration) + error, lane, false));
        }
        var chart = new PlayChart(keys, notes, new([new(0, 468.75)]), overallDifficulty: 8);
        var judge = new Judgement(chart, mods, profile) { Analysis = new(chart.StartMs, chart.EndMs) };
        inputs.Sort((a, b) => a.TimeMs.CompareTo(b.TimeMs));
        foreach (var edge in inputs) judge.Apply(edge);
        judge.Advance(chart.EndMs + 2000);
        Dictionary result = new()
        {
            ["layout"] = $"{keys}K", ["objects"] = chart.Count, ["holds"] = chart.NormalHolds, ["end"] = chart.EndMs, ["bpm"] = 128,
            ["title"] = "Blue Signal", ["artist"] = "YOKKO", ["creator"] = "YOKKO Neko",
            ["version"] = "Overdrive", ["format"] = "osu!mania", ["stars"] = 5.76, ["star_system"] = "osu!mania",
            ["previous"] = 973201, ["personal"] = 97.3201, ["watched"] = false, ["practice"] = false,
            ["replay"] = "", ["mods"] = string.Join("  ", mods.DisplayLabels), ["rate"] = mods.PlaybackRate,
            ["multiplier"] = mods.ScoreMultiplier, ["score_warning"] = "", ["warning"] = ""
        };
        RoundResults.AddPerformance(result, judge);
        return result;
    }
}
#endif
