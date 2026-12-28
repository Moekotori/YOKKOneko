using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

// Read only the selected difficulty and its input. No audio, live settings or score writes.
public sealed record ScoreReview(PlayChart Chart, PlayReplay Replay, Judgement Judge, ChartDifficulty? Rating)
{
    public static ScoreReview Read(IndexedChart entry, string profile, string path, StarAlgorithm algorithm,
        MsdCalculator? calculator, CancellationToken token)
    {
        var meta = entry.Metadata;
        bool local = path.StartsWith("@local:", StringComparison.Ordinal);
        var replay = local
            ? new ReplayStore(profile).Open(path[7..], SongHistory.Identity(entry), meta.Format,
                meta.LaneCount, meta.HasScratch ? meta.Bms(true).Lanes : null).Replay
            : ReplayFiles.Open(path, [entry], 0, token).Replay;
        token.ThrowIfCancellationRequested();
        var raw = PlayFiles.ReadNotes(entry, token, meta.HasScratch && replay.Keys != meta.LaneCount);
        replay.ValidateKeys(raw.Keys);
        var rules = replay.Profile.ForChart(raw.HasMines);
        var chart = ManiaBeatmapModTransformer.Apply(raw, replay.Mods, replay.LaneMap).ForJudgement(rules);
        var judge = new ReplayStudy(chart, replay).Evaluate(rules, 0, token);
        token.ThrowIfCancellationRequested();
        // Local scores carry the rating saved at play time.
        return new(chart, replay, judge, local ? null :
            ChartDifficulty.Calculate(chart, replay.Mods, algorithm: algorithm, calculator: calculator));
    }
}
