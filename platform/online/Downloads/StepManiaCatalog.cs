using System.Globalization;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Online.Downloads;

// SMO publishes the entire pack directory as one CSV. Cache compact metadata, never
// the ZIPs, and materialize URLs only for the visible results. PackType is not a key count.
internal sealed class StepManiaCatalog(ChartHttp http)
{
    internal const string Site = "https://stepmaniaonline.net";
    private sealed record Pack(int Id, string Title, int Songs, long Bytes, string Type, string Style);
    private sealed record Index(Pack[] Rows, long Loaded);
    private volatile Index? index;

    public async Task<ChartPage> Search(ChartQuery query, int offset, CancellationToken token, int? id = null)
    {
        if (id == null)
        {
            string term = query.Text;
            id = term.StartsWith("pack=", StringComparison.OrdinalIgnoreCase)
                ? ChartLinks.Positive(term[5..]) ?? throw new DownloadException("link")
                : ChartLinks.Positive(term);
        }
        var cached = index;
        if (cached == null || Environment.TickCount64 - cached.Loaded >= 5 * 60_000)
        {
            using var buffer = new MemoryStream();
            await http.ReadAsync(new Uri(Site + "/api/packs"), buffer, null, token);
            var rows = Parse(Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length), token);
            token.ThrowIfCancellationRequested();
            index = cached = new(rows, Environment.TickCount64);
        }

        var terms = id.HasValue ? [] : query.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var items = new List<ChartOffer>(ChartFeed.PageSize);
        int skipped = 0, first = -1, next = -1;
        for (int i = 0; i < cached.Rows.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var pack = cached.Rows[i];
            if (id.HasValue && pack.Id != id || query.PackType.Length > 0 && query.PackType != pack.Type) continue;
            if (!Matches(pack.Title, terms) || !query.Songs.Matches(pack.Songs) ||
                !query.Fields.MatchesPackTitle(pack.Title) || skipped++ < offset) continue;
            if (items.Count == ChartFeed.PageSize)
            {
                next = offset + items.Count;
                break;
            }
            if (first < 0) first = i;
            items.Add(Offer(pack));
        }
        return new(items.ToArray(), next)
        {
            CoverIndex = first < 0 ? null : StepManiaBanners.Index(first, id.HasValue ? items[0].Title : query.Text)
        };
    }

    private static bool Matches(string title, string[] terms)
    {
        foreach (string term in terms)
            if (!title.Contains(term, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static Pack[] Parse(string text, CancellationToken token)
    {
        var rows = new List<Pack>();
        var seen = new HashSet<int>();
        // Only the name is quoted. Split around it first to preserve commas and doubled quotes.
        Span<Range> fields = stackalloc Range[6];
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            int open = line.IndexOf('"'), close = line.LastIndexOf('"');
            if (open < 2 || close <= open + 1 || line[open..close].Length > 1024) continue;
            var prefix = line[..open].TrimEnd();
            var tail = line[(close + 1)..].TrimStart();
            if (!prefix.EndsWith(",") || !tail.StartsWith(",") ||
                !int.TryParse(prefix[..^1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id <= 0)
                continue;
            var data = tail[1..];
            if (data.Split(fields, ',', StringSplitOptions.TrimEntries) < 5 ||
                !int.TryParse(data[fields[0]], NumberStyles.None, CultureInfo.InvariantCulture, out int songs) || songs <= 0 ||
                !long.TryParse(data[fields[1]], NumberStyles.None, CultureInfo.InvariantCulture, out long size) || size <= 0 ||
                !seen.Add(id)) continue;
            string name = line[(open + 1)..close].Trim().ToString().Replace("\"\"", "\"");
            if (name.Length == 0) continue;
            rows.Add(new(id, name, songs, size, data[fields[3]].ToString(), data[fields[4]].ToString()));
            if (rows.Count > 32_768) throw new DownloadException("service");
        }
        if (rows.Count == 0) throw new DownloadException("service");
        rows.Sort(static (a, b) => b.Id.CompareTo(a.Id));
        return rows.ToArray();
    }

    private static ChartOffer Offer(Pack pack)
    {
        bool large = pack.Bytes > ChartHttp.PackageLimit;
        string size = pack.Bytes < 1 << 20 ? $"{(pack.Bytes + 1023) / 1024} KiB" :
            (pack.Bytes / 1048576d).ToString("0.#", CultureInfo.InvariantCulture) + " MiB";
        string style = pack.Style switch
        {
            "technical" => "Tech", "stamina" => "Stamina", "mods" => "Mods", "all around" => "All Around", _ => ""
        };
        string detail = $"#{pack.Id}   ·   {size}" + (style == "" ? "" : "   ·   " + style);
        return new(ChartFormat.Etterna, pack.Title, "StepMania Online", detail, detail,
            large ? [] : [new("StepMania Online", new($"{Site}/download/pack/{pack.Id}/")),
                new("SMO Mirror", new($"{Site}/download/mirror/{pack.Id}/"))],
            new Uri($"{Site}/pack/{pack.Id}"))
        {
            Listing = ChartListing.StepMania, SongCount = pack.Songs, Oversized = large, PackType = pack.Type
        };
    }
}
