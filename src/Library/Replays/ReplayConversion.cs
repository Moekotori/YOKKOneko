using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import.Replays;
using YokkoNeko.Library.Selection;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Replays;

// Convert only against the matched difficulty. External clocks may predate chart time.
internal static class ReplayConversion
{
    public static void Write(Stream output, ReplayRecording recording, IndexedChart entry, string format, string fileName)
    {
        var header = recording.Header;
        var meta = entry.Metadata;
        if (new ReplayMatches([entry], [header], default).Find(header) < 0 || !ReplayMatches.Fits(header, meta))
            throw new InvalidDataException("issue.replay.mismatch");
        if (format == "osr" && (meta.Format != ChartFormat.OsuMania || entry.OsuMd5 == null))
            throw new InvalidDataException("issue.export.osu");
        if (format == "qr" && (meta.LaneCount is not (4 or 7) ||
            meta.Format is not (ChartFormat.Quaver or ChartFormat.OsuMania or ChartFormat.Etterna) ||
            (entry.OsuMd5 ?? meta.ReplayKey) == null))
            throw new InvalidDataException("issue.export.quaver");

        if (format == "mr" && (meta.Format != ChartFormat.Malody || meta.ReplayKey is not { Length: 32 }))
            throw new InvalidDataException("issue.export.malody");
        if (format == "ettr" && (meta.Format != ChartFormat.Etterna || meta.ReplayKey is not { Length: 41 }))
            throw new InvalidDataException("issue.export.etterna");

        var replay = recording.Bind(meta);
        var raw = PlayFiles.ReadNotes(entry, default, meta.HasScratch && replay.Keys != meta.LaneCount);
        replay.ValidateKeys(raw.Keys);
        if (!replay.LaneMap.IsEmpty && !ManiaBeatmapModTransformer.SameArrangement(raw, replay.Mods, replay))
            throw new InvalidDataException("issue.export.mods");
        double origin = replay.OriginOffset(raw.ReplayOffsetMs);
        if (format == "ynr")
        {
            var inputs = replay.Inputs.ToArray();
            for (int i = 0; i < inputs.Length; i++)
            {
                double at = inputs[i].TimeMs + origin;
                if (at is < -60000 or > 86460000) throw new InvalidDataException("issue.replay.lane");
                inputs[i] = inputs[i] with { TimeMs = at };
            }
            ReplayStore.Write(output, SongHistory.Identity(entry), meta.Format, raw.Keys, replay.RecordedOffsetMs ?? 0,
                replay.Profile, replay.Mods, inputs, header.Summary, replay.PlayedAt, replay.StoppedAtMs);
            return;
        }

        if (replay.Inputs.IsEmpty || replay.Inputs.Length > ReplayReader.MaxEvents || replay.StoppedAtMs != null)
            throw new InvalidDataException("issue.export.incomplete");
        foreach (ref readonly var input in replay.Inputs)
            if (input.RegripCode != 0) throw new InvalidDataException("issue.export.incomplete");

        var rules = format switch
        {
            "mr" => MalodyExport.Profile(replay.Profile),
            "ettr" => JudgementProfile.Preset(JudgeStyle.Etterna) with { MinesEnabled = replay.Profile.MinesEnabled },
            _ => replay.Profile.ForChart(raw.HasMines)
        };
        var chart = ManiaBeatmapModTransformer.Apply(raw, replay.Mods, replay.LaneMap).ForJudgement(rules);
        if (format == "ettr")
        {
            EtternaExport.Write(output, fileName, meta.ReplayKey!, chart, replay, rules, origin);
            return;
        }
        var judge = new ReplayStudy(chart, replay).Evaluate(rules, 0);
        var summary = header.Summary ?? new ReplaySummary(judge.Score, judge.Result.MaxCombo);
        using var writer = new BinaryWriter(output, System.Text.Encoding.UTF8, leaveOpen: true);
        if (format == "mr")
            MalodyExport.Write(writer, meta, replay, rules.Level, summary, judge.Result, origin);
        else if (format == "osr")
            OsuExport.Write(writer, entry.OsuMd5!, replay, summary, judge.Result, origin - raw.ReplayOffsetMs);
        else
            QuaverExport.Write(writer, entry.OsuMd5 ?? meta.ReplayKey!, raw.Keys, replay, summary, judge.Result, origin);
    }
}
