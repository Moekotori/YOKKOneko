using System.IO.Compression;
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
            using var archive = chart.File.Entry == null ? null : new ZipArchive(input, ZipArchiveMode.Read, true);
            var entry = archive?.GetEntry(chart.File.Entry!);
            if (archive != null && entry == null) throw new InvalidDataException("Missing chart in archive.");
            long length = entry?.Length ?? input.Length;
            if (length is <= 0 or > ChartIndexer.MaxChartBytes) throw new InvalidDataException("Invalid chart size.");
            using var member = entry?.Open();
            var extension = chart.Source == ChartSource.Lazer ? ".osu" : Path.GetExtension(chart.File.Entry ?? chart.File.Path);
            var (metadata, hash, md5) = ChartIndexer.Parse(member ?? input, (int)length, extension, token);
            if (metadata == null || (chart.Sha256 != null ? hash != chart.Sha256 :
                md5 == null || !md5.Equals(chart.OsuMd5, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Chart changed. Refresh the library before reading details.");
            if (chart.Source != ChartSource.Lazer && chart.Sha256 != null) return chart;
            var background = chart.Background;
            if (chart.Source == ChartSource.Local && LibraryPaths.RelativeName(metadata.BackgroundName) is { } name)
                background = LibraryPaths.LocalAsset(Path.GetDirectoryName(chart.File.Path)!, name) ?? background;
            var info = metadata with
            {
                CommonBpm = chart.Metadata.CommonBpm,
                PlayableLengthMs = chart.Metadata.PlayableLengthMs ?? metadata.PlayableLengthMs,
                BeatmapId = chart.Metadata.BeatmapId ?? metadata.BeatmapId,
                BeatmapSetId = chart.Metadata.BeatmapSetId ?? metadata.BeatmapSetId,
                Osu = metadata.Osu! with
                {
                    StarRating = chart.Metadata.Osu?.StarRating, Stable = chart.Metadata.Osu?.Stable
                }
            };
            return chart with { Metadata = info, Sha256 = hash, Background = background };
        }, token);
}
