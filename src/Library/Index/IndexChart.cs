using YokkoNeko.Core;

namespace YokkoNeko.Library.Index;

// On-disk difficulty schema. Keep the wire order explicit, independent of reflection,
// computed properties and the JSON formats used for scores and player settings.
internal static class IndexChart
{
    // Older SM/SSC records omit all but the four- and seven-column difficulties.
    private const byte SimfileLayouts = 6, SimfileSamples = 7;

    public static void Write(IndexOutput w, IndexedChart chart)
    {
        w.Write((byte)chart.Source);
        w.FileRef(chart.File);
        w.FileRef(chart.Audio);
        w.FileRef(chart.Background);
        w.FileRef(chart.Preview);
        w.Write(chart.FileSize);
        w.Write(chart.LastWriteUtcTicks);
        w.Text(chart.Sha256);
        w.Text(chart.OsuMd5);
        w.Text(chart.SelectedStoryboard);
        if (chart.Source == ChartSource.Lazer)
        {
            Span<byte> bytes = stackalloc byte[16];
            (chart.LazerSetId ?? throw new InvalidDataException("issue.library.index")).TryWriteBytes(bytes);
            w.Write(bytes);
        }

        var m = chart.Metadata;
        w.Write((byte)m.Format);
        w.Text(m.Title);
        w.Text(m.Artist);
        w.Text(m.Creator);
        w.Text(m.Difficulty);
        w.Integer(m.Keys);
        w.Integer(m.NoteCount);
        w.Integer(m.HoldCount);
        w.Number(m.InitialBpm);
        w.Number(m.EndTimeMs);
        w.Text(m.AudioName);
        w.Text(m.BackgroundName);
        w.Integer(m.PreviewTimeMs);
        w.Text(m.PreviewName);
        w.Text(m.TitleUnicode);
        w.Text(m.ArtistUnicode);
        w.Integer(m.BeatmapId);
        w.Integer(m.BeatmapSetId);
        w.Write(m.HasScratch);
        if (m.HasScratch) { w.Write(m.ScratchCount); w.Write(m.ScratchHolds); }
        w.Text(m.PlayLevel);
        w.Number(m.CommonBpm);
        w.Number(m.PlayableLengthMs);
        w.Write(m.DifficultyIndex);
        w.Integer(m.BmsRank);
        // Tagged extensions let unrelated formats keep their cached summaries.
        if (m.BmsDifficulty is { } bms)
        {
            // Tag 4 keeps the same payload, with SWITCH, STP and legacy ZIP names resolved.
            w.Write((byte)(chart.NeedsFormatRefresh ? 3 : 4));
            w.Number(bms.Rank);
            w.Number(bms.Total);
            w.Write(bms.RankIsPercent);
        }
        if (m.Format == ChartFormat.Etterna && !chart.NeedsFormatRefresh)
            w.Write(m.SimfileSampleTrack ? SimfileSamples : SimfileLayouts);
        else w.Write((byte)(m.HasBmsSamples switch { null => 0, false => 1, true => 2 }));
        // The auxiliary digest slot was previously empty for BMS.
        w.Text(m.Format == ChartFormat.Bms ? m.BmsMd5 : m.ReplayKey);
        w.Write(m.Osu != null);
        if (m.Osu is not { } osu) return;
        w.Text(osu.Source);
        w.Text(osu.Tags);
        w.Write(osu.CircleSize);
        w.Write(osu.OverallDifficulty);
        w.Write(osu.ApproachRate);
        w.Write(osu.DrainRate);
        w.Number(osu.StarRating);
        // Tag 3 extends the lazer-only fields in tag 2 with DateSubmitted.
        if (osu.OnlineStatus is int status)
        {
            w.Write((byte)(osu.SubmittedUtcTicks > 0 ? 3 : 2));
            w.Write(status);
            w.Write(osu.AddedUtcTicks);
            w.Write(osu.PlayedUtcTicks);
            w.Write(osu.RankedUtcTicks);
            if (osu.SubmittedUtcTicks > 0) w.Write(osu.SubmittedUtcTicks);
            return;
        }
        w.Write(osu.Stable != null);
        if (osu.Stable is not { } stable) return;
        w.Write(stable.RankedStatus);
        w.Write(stable.BeatmapId);
        w.Write(stable.BeatmapSetId);
        w.Write(stable.LocalOffsetMs);
        w.Write(stable.OnlineOffsetMs);
        w.Write(stable.DrainSeconds);
        w.Write(stable.TotalTimeMs);
        w.Write(stable.Unplayed);
        w.Write(stable.LastPlayedTicks);
        w.Write(stable.Grade);
        w.Write(stable.ManiaScrollSpeed);
        w.Number(stable.NoModStars);
    }

    public static IndexedChart Read(IndexInput r, string? database, IndexedChart? previous)
    {
        var source = (ChartSource)r.ReadByte();
        // Adjacent difficulties often share the same media, including inside archives.
        var file = r.FileRef(previous?.File) ?? throw new InvalidDataException("issue.library.index");
        var audio = r.FileRef(previous?.Audio);
        var background = r.FileRef(previous?.Background);
        var preview = r.FileRef(previous?.Preview);
        long size = r.ReadInt64(), ticks = r.ReadInt64();
        string? sha = r.Text(), md5 = r.Text(), storyboard = r.Text();
        if (!Enum.IsDefined(source) || size <= 0 || ticks < 0 ||
            (source == ChartSource.Lazer) != (database != null) ||
            (source is ChartSource.Osz or ChartSource.Archive) != (file.Entry != null) ||
            (sha == null ? md5?.Length != 32 : sha.Length != 64))
            throw new InvalidDataException("issue.library.index");
        Guid? set = null;
        if (source == ChartSource.Lazer)
        {
            Span<byte> bytes = stackalloc byte[16];
            r.BaseStream.ReadExactly(bytes);
            set = new Guid(bytes);
        }

        var format = (ChartFormat)r.ReadByte();
        if (!Enum.IsDefined(format)) throw new InvalidDataException("issue.library.index");
        string title = r.Required(), artist = r.Required(), creator = r.Required(), difficulty = r.Required();
        int? keys = r.Integer(), notes = r.Integer(), holds = r.Integer();
        double? initial = r.Number(), end = r.Number();
        string? track = r.Text(), cover = r.Text();
        int? time = r.Integer();
        string? sample = r.Text(), localTitle = r.Text(), localArtist = r.Text();
        int? id = r.Integer(), setId = r.Integer();
        bool scratch = r.ReadBoolean();
        int scratches = scratch ? r.Count(notes ?? 0) : 0;
        int scratchHolds = scratch ? r.Count(scratches) : 0;
        string? level = r.Text();
        double? common = r.Number(), length = r.Number();
        int index = r.Count(int.MaxValue);
        int? rank = r.Integer();
        byte tag = r.ReadByte();
        BmsDifficulty? bms = null;
        bool refresh = tag == 3 && format == ChartFormat.Bms;
        bool sampleTrack = false;
        if (format == ChartFormat.Etterna)
        {
            sampleTrack = tag == SimfileSamples;
            refresh = !sampleTrack && tag != SimfileLayouts;
            if (tag is 5 or SimfileLayouts or SimfileSamples) tag = 0;
        }
        if (tag is 3 or 4 && format == ChartFormat.Bms)
        {
            bms = new(r.Number(), r.Number(), r.ReadBoolean(),
                Bmson: (file.Entry ?? file.Path).EndsWith(".bmson", StringComparison.OrdinalIgnoreCase));
            tag = r.ReadByte();
        }
        bool? hasSamples = tag switch { 0 => null, 1 => false, 2 => true, _ => throw new InvalidDataException("issue.library.index") };
        string? replayKey = r.Text();
        var metadata = new ChartMetadata(format, title, artist, creator, difficulty, keys, notes, holds, initial,
            end, track, cover, time, sample, localTitle, localArtist, id, setId, scratch, level, common, length,
            r.ReadBoolean() ? ReadOsu(r) : null, index)
        {
            BmsRank = rank, BmsDifficulty = bms, HasBmsSamples = hasSamples,
            SimfileSampleTrack = sampleTrack,
            ReplayKey = format == ChartFormat.Bms ? null : replayKey,
            BmsMd5 = format == ChartFormat.Bms ? replayKey : null,
            ScratchCount = scratches, ScratchHolds = scratchHolds
        };
        return new(source, file, sha, metadata, audio, background, preview, size, ticks, md5, set)
        {
            LazerDatabase = database, SelectedStoryboard = storyboard, NeedsFormatRefresh = refresh
        };
    }

    private static OsuDifficulty ReadOsu(IndexInput r)
    {
        string source = r.Required(), tags = r.Required();
        double cs = r.ReadDouble(), od = r.ReadDouble(), ar = r.ReadDouble(), hp = r.ReadDouble();
        double? stars = r.Number();
        byte tag = r.ReadByte();
        return tag switch
        {
            0 => new(source, tags, cs, od, ar, hp, stars),
            1 => new(source, tags, cs, od, ar, hp, stars, new StableBeatmap(r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadInt16(),
                r.ReadInt16(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), r.ReadInt64(), r.ReadByte(),
                r.ReadByte(), r.Number())),
            2 or 3 => new(source, tags, cs, od, ar, hp, stars)
                { OnlineStatus = r.ReadInt32(), AddedUtcTicks = r.ReadInt64(), PlayedUtcTicks = r.ReadInt64(),
                    RankedUtcTicks = r.ReadInt64(), SubmittedUtcTicks = tag == 3 ? r.ReadInt64() : 0 },
            _ => throw new InvalidDataException("issue.library.index")
        };
    }
}
