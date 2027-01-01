using Realms;
using YokkoNeko.Core;

namespace YokkoNeko.Library;

internal static class LazerMetadata
{
    public static (ChartMetadata Metadata, string Md5)? Read(DynamicObjectApi map, int setId,
        DynamicObjectApi set, string path, string hash, CancellationToken token)
    {
        string? rule = map.Get<IRealmObject>("Ruleset")?.DynamicApi.Get<string>("ShortName");
        ChartFormat? format = rule switch
        {
            "mania" => ChartFormat.OsuMania, "osu" => ChartFormat.OsuStandard,
            "taiko" => ChartFormat.OsuTaiko, "fruits" => ChartFormat.OsuCatch,
            _ => null
        };
        if (format == null && !string.IsNullOrEmpty(rule)) return null;
        string md5 = Optional(map, "MD5Hash", "");
        var info = map.Get<IRealmObject>("Metadata");
        var settings = map.Get<IEmbeddedObject>("Difficulty");
        var creator = info?.DynamicApi.Get<IEmbeddedObject>("Author");
        string? audio = info?.DynamicApi.Get<string>("AudioFile");
        int id = map.Get<int>("OnlineID");
        double stars = map.Get<double>("StarRating");
        OsuDifficulty Difficulty(string source, string tags, double cs, double od, double ar, double hp) =>
            new(source, tags, cs, od, ar, hp, stars >= 0 && double.IsFinite(stars) ? stars : null)
            {
                OnlineStatus = Optional(map, "Status", -3),
                PlayedUtcTicks = Optional<DateTimeOffset?>(map, "LastPlayed", null)?.UtcTicks ?? 0,
                SubmittedUtcTicks = Optional<DateTimeOffset?>(set, "DateSubmitted", null)?.UtcTicks ?? 0,
                RankedUtcTicks = Optional<DateTimeOffset?>(set, "DateRanked", null)?.UtcTicks ?? 0,
                AddedUtcTicks = Optional<DateTimeOffset>(set, "DateAdded", default).UtcTicks
            };

        if (format == null || info == null || settings == null || creator == null ||
            md5 is not { Length: 32 } || md5.AsSpan().IndexOfAnyExcept("0123456789abcdefABCDEF") >= 0 ||
            string.IsNullOrWhiteSpace(audio))
        {
            // An incomplete Realm row must not give unrelated maps the same empty
            // history key. Only read this blob and verify it against the file store.
            using var input = File.OpenRead(path);
            if (input.Length is <= 0 or > ChartIndexer.MaxChartBytes)
                throw new InvalidDataException("issue.library.chart_size");
            var (charts, sha, digest) = ChartIndexer.Parse(input, (int)input.Length, ".osu", token);
            if (charts.Count != 1 || digest == null || !sha.Equals(hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("issue.lazer.hash");
            var metadata = charts[0];
            var osu = metadata.Osu!;
            return (metadata with
            {
                BeatmapId = id > 0 ? id : metadata.BeatmapId,
                BeatmapSetId = setId > 0 ? setId : metadata.BeatmapSetId,
                Osu = Difficulty(osu.Source, osu.Tags, osu.CircleSize, osu.OverallDifficulty,
                    osu.ApproachRate, osu.DrainRate)
            }, digest);
        }

        var meta = info.DynamicApi;
        var difficulty = settings.DynamicApi;
        bool mania = format == ChartFormat.OsuMania;
        float cs = difficulty.Get<float>("CircleSize");
        int? keys = mania ? (int)Math.Round(cs) : null;
        if (keys is < 1 or > 20) throw new InvalidDataException("issue.lazer.keys");
        return (new ChartMetadata(
            format.Value,
            meta.Get<string>("Title"), meta.Get<string>("Artist"), creator.DynamicApi.Get<string>("Username"),
            map.Get<string>("DifficultyName"), keys,
            NonNegative(map.Get<int>("TotalObjectCount")), mania ? NonNegative(map.Get<int>("EndTimeObjectCount")) : 0,
            null, null, audio, meta.Get<string>("BackgroundFile"),
            NonNegative(meta.Get<int>("PreviewTime")),
            TitleUnicode: meta.Get<string>("TitleUnicode"), ArtistUnicode: meta.Get<string>("ArtistUnicode"),
            BeatmapId: id > 0 ? id : null, BeatmapSetId: setId > 0 ? setId : null,
            CommonBpm: map.Get<double>("BPM"), PlayableLengthMs: map.Get<double>("Length"),
            Osu: Difficulty(meta.Get<string>("Source"), meta.Get<string>("Tags"), cs,
                difficulty.Get<float>("OverallDifficulty"), difficulty.Get<float>("ApproachRate"),
                difficulty.Get<float>("DrainRate"))), md5);
    }

    private static T Optional<T>(DynamicObjectApi row, string name, T fallback)
    {
        try { return row.Get<T>(name); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException
            or InvalidCastException or MissingMemberException or Realms.Exceptions.RealmException) { return fallback; }
    }

    private static int? NonNegative(int value) => value >= 0 ? value : null;
}
