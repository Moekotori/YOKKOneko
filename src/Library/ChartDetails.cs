using YokkoNeko.Core;

namespace YokkoNeko.Library;

public static class ChartDetails
{
    // Read just this difficulty, including fields not stored by Realm.
    public static async Task<ChartMetadata> ReadMetadataAsync(this IndexedChart chart, CancellationToken token = default)
        => (await ReadDetailsAsync(chart, token).ConfigureAwait(false)).Metadata;

    public static Task<IndexedChart> ReadDetailsAsync(this IndexedChart chart, CancellationToken token = default)
        => Task.Run(() =>
        {
            using var input = File.OpenRead(chart.File.Path);
            using var archive = ChartArchive.Open(input, chart.File, token);
            var entry = archive?.GetEntry(chart.File.Entry!);
            if (archive != null && entry == null) throw new InvalidDataException("issue.archive.no_chart");
            long length = entry?.Length ?? input.Length;
            if (length is <= 0 or > ChartIndexer.MaxChartBytes) throw new InvalidDataException("issue.library.chart_size");
            using var member = entry?.Open();
            var (all, hash, md5) = ChartIndexer.Parse(member ?? input, (int)length, chart.Extension, token,
                fileName: chart.File.Entry ?? chart.File.Path);
            var metadata = all.FirstOrDefault(m => m.DifficultyIndex == chart.Metadata.DifficultyIndex);
            if (metadata == null || (chart.Sha256 != null ? hash != chart.Sha256 :
                md5 == null || !md5.Equals(chart.OsuMd5, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("issue.library.refresh");
            if (chart.Source != ChartSource.Lazer && chart.Sha256 != null) return chart;
            var background = chart.Background;
            if (chart.Source == ChartSource.Local)
            {
                string folder = Path.GetDirectoryName(chart.File.Path)!;
                if (LibraryPaths.RelativeName(metadata.BackgroundName) is { } name)
                    background = LibraryPaths.LocalAsset(folder, name) ?? background;
                else if (background == null && string.IsNullOrWhiteSpace(metadata.BackgroundName))
                    background = OsuCover.Find(asset => LibraryPaths.LocalAsset(folder, asset));
            }
            var info = metadata with
            {
                CommonBpm = chart.Metadata.CommonBpm ?? metadata.CommonBpm,
                PlayableLengthMs = chart.Metadata.PlayableLengthMs ?? metadata.PlayableLengthMs,
                BeatmapId = chart.Metadata.BeatmapId ?? metadata.BeatmapId,
                BeatmapSetId = chart.Metadata.BeatmapSetId ?? metadata.BeatmapSetId,
                Osu = metadata.Osu! with
                {
                    StarRating = chart.Metadata.Osu?.StarRating, Stable = chart.Metadata.Osu?.Stable,
                    OnlineStatus = chart.Metadata.Osu?.OnlineStatus,
                    AddedUtcTicks = chart.Metadata.Osu?.AddedUtcTicks ?? 0,
                    PlayedUtcTicks = chart.Metadata.Osu?.PlayedUtcTicks ?? 0,
                    RankedUtcTicks = chart.Metadata.Osu?.RankedUtcTicks ?? 0,
                    SubmittedUtcTicks = chart.Metadata.Osu?.SubmittedUtcTicks ?? 0
                }
            };
            return chart with { Metadata = info, Sha256 = hash, Background = background };
        }, token);
}
