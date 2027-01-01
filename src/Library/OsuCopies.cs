namespace YokkoNeko.Library;

// Build a view only. Keep the selected file, samples, music and checksum together.
// Persisting this joined metadata would leak one client's state into the other's index.
internal static class OsuCopies
{
    public static IndexedChart Merge(IndexedChart current, IndexedChart copy, bool offline)
    {
        if (offline) return current;
        if (Prefer(copy, current)) (current, copy) = (copy, current);
        var m = current.Metadata;
        var other = copy.Metadata;
        if (m.Osu is not { } osu || other.Osu is not { } extra) return current;
        var status = osu.OnlineStatus is null or -3 ? extra.OnlineStatus : osu.OnlineStatus;
        var stable = osu.Stable ?? extra.Stable;
        var metadata = m with
        {
            BeatmapId = m.BeatmapId ?? other.BeatmapId,
            BeatmapSetId = m.BeatmapSetId ?? other.BeatmapSetId,
            CommonBpm = m.CommonBpm ?? other.CommonBpm,
            PlayableLengthMs = m.PlayableLengthMs ?? other.PlayableLengthMs,
            PreviewTimeMs = m.PreviewTimeMs ?? other.PreviewTimeMs,
            Osu = osu with
            {
                Stable = stable,
                OnlineStatus = status == -3 && stable != null ? null : status,
                StarRating = osu.StarRating ?? extra.StarRating,
                AddedUtcTicks = Math.Max(osu.AddedUtcTicks, extra.AddedUtcTicks),
                PlayedUtcTicks = Math.Max(osu.PlayedUtcTicks, extra.PlayedUtcTicks),
                SubmittedUtcTicks = Math.Max(osu.SubmittedUtcTicks, extra.SubmittedUtcTicks),
                RankedUtcTicks = Math.Max(osu.RankedUtcTicks, extra.RankedUtcTicks)
            }
        };
        var cover = current.Background ?? copy.Background;
        return metadata == m && cover == current.Background ? current :
            current with { Metadata = metadata, Background = cover };
    }

    public static bool Prefer(IndexedChart candidate, IndexedChart previous)
    {
        bool playable = PlayFiles.Supported(candidate);
        if (playable != PlayFiles.Supported(previous)) return playable;
        bool silent = PlayFiles.IsVirtual(candidate);
        if (silent != PlayFiles.IsVirtual(previous)) return !silent;
        return Priority(candidate) > Priority(previous);
    }

    private static int Priority(IndexedChart chart) => chart.Source switch
    {
        ChartSource.Local => 2,
        ChartSource.Lazer => 1,
        _ => 0
    };
}
