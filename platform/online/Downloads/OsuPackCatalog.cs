using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

// The public index has no key or star data. Keep only the compact mania rows, then get
// the selected pack's track list on demand. The individual .osz mirrors do not serve pack IDs.
internal sealed class OsuPackCatalog(ChartHttp http)
{
    private const string Api = "https://mirror.hinamizawa.ai/v3/osu/packs";
    private sealed record Index(ChartOffer[] Packs, long Loaded);
    private volatile Index? index;

    public static string? Tag(string value, bool allowNumber = false)
    {
        if (value.StartsWith("SM", StringComparison.OrdinalIgnoreCase)) value = value[2..];
        else if (!allowNumber) return null;
        return ChartLinks.Positive(value.TrimStart('#')) is int id ? $"SM{id}" : null;
    }

    public async Task<ChartPage> Search(ChartQuery query, int offset, CancellationToken token)
    {
        string term = query.Text;
        if (term.StartsWith("pack=", StringComparison.OrdinalIgnoreCase))
            return await Lookup(Tag(term[5..], true) ?? throw new DownloadException("pack_tag"), query, token);
        if (Tag(term, true) is { } tag) return await Lookup(tag, query, token);
        var current = index;
        if (current == null || Environment.TickCount64 - current.Loaded > 5 * 60_000)
        {
            using var data = await http.JsonAsync(Api + "?type=standard&limit=all", token);
            var packs = data.RootElement.Field("beatmap_packs").Rows()
                .Select(row => Offer(row, false)).OfType<ChartOffer>().Take(2048).ToArray();
            if (packs.Length == 0) throw new DownloadException("service");
            token.ThrowIfCancellationRequested();
            index = current = new(packs, Environment.TickCount64);
        }
        var rows = current.Packs.Where(p => term.Length == 0 ||
            p.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            p.Credit.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            p.PackTag!.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Where(query.MatchesListing).Skip(offset).Take(ChartFeed.PageSize + 1).ToArray();
        return rows.Length > ChartFeed.PageSize
            ? new(rows[..ChartFeed.PageSize], offset + ChartFeed.PageSize)
            : new(rows);
    }

    public async Task<ChartPage> Lookup(string tag, ChartQuery query, CancellationToken token)
    {
        if (query.DifficultyFiltered || query.Status.Length > 0) throw new DownloadException("osu_pack_filters");
        var item = await Detail(tag, token);
        return item == null ? new([]) : new([item]);
    }

    public async Task<PackTrack[]> Contents(string tag, CancellationToken token) =>
        (await Detail(tag, token))?.Tracks ?? [];

    private async Task<ChartOffer?> Detail(string tag, CancellationToken token)
    {
        if (Tag(tag) != tag) throw new DownloadException("pack_tag");
        using var data = await http.JsonAsync($"{Api}/{tag}", token);
        var item = Offer(data.RootElement, true);
        return item?.PackTag == tag ? item : null;
    }

    private static ChartOffer? Offer(JsonElement row, bool detail)
    {
        if (row.Integer("ruleset_id") != 3 || Tag(row.Text("tag")) is not { } tag ||
            row.Text("pack_type") != "standard") return null;
        var tracks = detail ? row.Field("beatmapsets").Rows().Take(512)
            .Select(song => new PackTrack(song.Prefer("title_unicode", "title"), song.Prefer("artist_unicode", "artist"),
                song.Integer("id"), OsuCatalog.Thumbnail(song, song.Integer("id"))))
            .Where(song => song.Title.Length > 0).ToArray() : [];
        int count = detail ? tracks.Length : row.Integer("beatmapset_count");
        string date = row.Text("date");
        string name = row.Text("name");
        var sources = new List<ChartSource>();
        if (Uri.TryCreate(row.Text("url"), UriKind.Absolute, out var zip) && ChartHttp.Allowed(zip) &&
            zip.Host == "packs.ppy.sh" && zip.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
            Uri.UnescapeDataString(zip.AbsolutePath).StartsWith($"/{tag} ", StringComparison.OrdinalIgnoreCase))
            sources.Add(new("osu!", zip));
        // Older entries reference 7z archives. The secondary service offers a ZIP of OSZ files.
        sources.Add(new("hinai", new Uri($"{Api}/{tag}/download")));
        return new(ChartFormat.OsuMania, name.Length > 0 ? name : tag, "osu!mania", row.Text("author"),
            date.Length >= 10 ? date[..10] : "", sources.ToArray(), new($"https://osu.ppy.sh/beatmaps/packs/{tag}"))
        {
            PackTag = tag, SongCount = count, Tracks = tracks
        };
    }
}
