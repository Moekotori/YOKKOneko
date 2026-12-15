using Realms;
using YokkoNeko.Core;

namespace YokkoNeko.Library;

internal static class LazerMetadata
{
    public static ChartMetadata? Read(DynamicObjectApi map, int setId)
    {
        string rule = map.Get<IRealmObject>("Ruleset").DynamicApi.Get<string>("ShortName");
        ChartFormat? format = rule switch
        {
            "mania" => ChartFormat.OsuMania, "osu" => ChartFormat.OsuStandard,
            "taiko" => ChartFormat.OsuTaiko, "fruits" => ChartFormat.OsuCatch,
            _ => null
        };
        if (format == null) return null;
        bool mania = rule == "mania";
        var meta = map.Get<IRealmObject>("Metadata").DynamicApi;
        var author = meta.Get<IEmbeddedObject>("Author").DynamicApi;
        var difficulty = map.Get<IEmbeddedObject>("Difficulty").DynamicApi;
        float cs = difficulty.Get<float>("CircleSize");
        double stars = map.Get<double>("StarRating");
        int? keys = mania ? (int)Math.Round(cs) : null;
        if (keys is < 1 or > 20) throw new InvalidDataException("Invalid lazer key count.");
        int id = map.Get<int>("OnlineID");
        return new ChartMetadata(
            format.Value,
            meta.Get<string>("Title"), meta.Get<string>("Artist"), author.Get<string>("Username"),
            map.Get<string>("DifficultyName"), keys,
            NonNegative(map.Get<int>("TotalObjectCount")), mania ? NonNegative(map.Get<int>("EndTimeObjectCount")) : 0,
            null, null, meta.Get<string>("AudioFile"), meta.Get<string>("BackgroundFile"),
            NonNegative(meta.Get<int>("PreviewTime")),
            TitleUnicode: meta.Get<string>("TitleUnicode"), ArtistUnicode: meta.Get<string>("ArtistUnicode"),
            BeatmapId: id > 0 ? id : null, BeatmapSetId: setId > 0 ? setId : null,
            CommonBpm: map.Get<double>("BPM"), PlayableLengthMs: map.Get<double>("Length"),
            Osu: new(meta.Get<string>("Source"), meta.Get<string>("Tags"), cs,
                difficulty.Get<float>("OverallDifficulty"), difficulty.Get<float>("ApproachRate"),
                difficulty.Get<float>("DrainRate"), stars >= 0 ? stars : null));
    }

    private static int? NonNegative(int value) => value >= 0 ? value : null;
}
