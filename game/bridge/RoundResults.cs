using Godot;
using Godot.Collections;
using YokkoNeko.Core.Play;
using YokkoNeko.Library;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Pack the stopped attempt only. The browser may already have switched charts,
// and replay rules, lane layout and practice bounds can differ from its preview.
internal static class RoundResults
{
    internal static Dictionary Pack(PlaySession session, IndexedChart current, int index, string layout,
        LocalScore? best, LocalScore? saved, string scoreWarning, string replayWarning, Variant suggestion)
    {
        var song = current.Metadata;
        var judge = session.Judge;
        var practice = session.Plan.Practice;
        Dictionary data = new()
        {
            ["chart"] = SongHistory.Identity(current), ["index"] = index, ["format"] = current.FormatName,
            ["title"] = SongCatalog.Title(song), ["artist"] = SongCatalog.Artist(song),
            ["creator"] = song.Creator, ["version"] = song.Difficulty, ["layout"] = layout,
            ["play_level"] = song.PlayLevel ?? "", ["objects"] = session.Chart.Count, ["holds"] = session.Chart.NormalHolds,
            ["bpm"] = song.CommonBpm is > 0 ? song.CommonBpm.Value : song.InitialBpm ?? 0,
            ["end"] = session.TrackEndMs, ["stars"] = session.Difficulty.Stars,
            ["star_system"] = ChartDifficulty.Name(session.Difficulty.Algorithm),
            ["unit"] = SongCatalog.RatingUnit(session.Difficulty.Algorithm, session.Difficulty.Stars),
            ["practice"] = session.IsPractice,
            ["nsv"] = session.IsNsv,
            ["from"] = practice?.StartMs ?? -1, ["to"] = practice?.EndMs ?? -1,
            ["watched"] = session.HasRecordedInput, ["from_replay"] = session.Replay != null,
            ["momo"] = session.HasCustomAutoplay,
            ["player"] = session.Replay?.Player ?? "", ["cinema"] = session.Mods.IsCinema,
            ["mods"] = string.Join("  ", session.Mods.DisplayLabels),
            ["rate"] = session.Mods.HasDynamicRate ? 0 : session.Mods.PlaybackRate,
            ["multiplier"] = session.Mods.ScoreMultiplier, ["fingerprint"] = session.Mods.Fingerprint,
            ["suggestion"] = suggestion, ["song_ms"] = session.Plan.SongMs, ["offset_ms"] = session.Plan.OffsetMs,
            ["review"] = session.Replay != null || session.CanReview && session.Recording is { Overflowed: false },
            ["previous"] = best?.Score ?? -1, ["personal"] = best?.Accuracy * 100 ?? -1,
            ["replay"] = saved?.ReplayId ?? "", ["score_warning"] = scoreWarning, ["warning"] = replayWarning,
            ["comparison"] = JudgementBridge.ReplayComparison(judge, session.Replay?.RecordedResult)
        };
        if (session.Dan is { } dan) data["dan"] = DanReport.Pack(dan, judge);
        else if (judge.Analysis?.DanSongs is { } songs) data["dan_songs"] = DanReport.Songs(songs);
        if (saved?.Ssr515 is { } ssr)
        {
            data["ssr"] = ssr;
            data["ssr_keys"] = saved.Keys;
        }
        data["has_offsets"] = judge.Timings?.Offsets is { Count: > 0 };
        AddPerformance(data, judge);
        return data;
    }

    internal static void AddPerformance(Dictionary data, Judgement judge)
    {
        var result = judge.Result;
        var timing = judge.Analysis!;
        data.Merge(new Dictionary
        {
            ["performance"] = PerformanceBreakdown.Pack(timing), ["can_loop"] = judge.Misses != null,
            ["failure"] = judge.Health.Failed.ToString(),
            ["early"] = timing.Early, ["late"] = timing.Late, ["hits"] = timing.Hits,
            ["mean"] = timing.MeanMs, ["median"] = timing.MedianMs, ["spread"] = timing.SpreadMs,
            ["sections"] = MissSections.Pack(judge.Misses), ["histogram"] = timing.Histogram(), ["curve"] = timing.Curve(),
            ["score"] = judge.Score, ["accuracy"] = result.Accuracy * 100,
            ["grade"] = result.Judged == 0 ? "" : LocalScore.GradeFor(result.Accuracy),
            ["judgement"] = judge.Rules.Label, ["judgement_key"] = judge.Rules.Fingerprint,
            ["split_hold"] = judge.Rules.SplitHold, ["no_release"] = judge.Rules.NoRelease,
            ["mines_enabled"] = judge.Rules.Profile.MinesEnabled,
            ["o2_score"] = judge.O2?.Score ?? -1, ["max_jam"] = judge.O2?.MaxJam ?? -1,
            ["by_bpm"] = judge.O2 != null, ["rescues"] = judge.O2 is { Enabled: true } o2 ? o2.Rescues : -1,
            ["judged"] = result.Judged, ["resolved"] = result.Count, ["total"] = judge.Total,
            ["ex_score"] = result.ExScore ?? -1, ["ticks"] = result.ComboTicks,
            ["mines"] = judge.TriggeredMines, ["avoided"] = result.AvoidedMines,
            ["grades"] = JudgementBridge.Breakdown(judge), ["score_details"] = JudgementBridge.ScoreDetails(judge),
            ["combo"] = result.MaxCombo, ["perfect"] = result.Perfect, ["great"] = result.Great,
            ["good"] = result.Good, ["miss"] = result.Mistakes
        });
    }
}
