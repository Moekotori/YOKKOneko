using System;
using System.Linq;
using Godot.Collections;
using YokkoNeko.Core.Dans;
using YokkoNeko.Library.Dans;
using YokkoNeko.Online.Downloads;
using YokkoNeko.Runtime.Downloads;

namespace YokkoNeko.Bridge;

// The download list can change filters while several works are still arriving.
// Keep the original target for the post-import selection until the next scan.
internal sealed class DanDownloadShelf(DanDirectory directory)
{
    private DanPack[] packs = [];
    private BmsGrade[] grades = [];
    private readonly System.Collections.Generic.Dictionary<string, int> requested = new();
    internal int[] Batch { get; private set; } = [];
    internal int PackageCount { get; private set; }
    internal bool BmsOnly => packs.Length == 0 && grades.Length > 0;

    public int Filter(string query, int keys, string series, string availability)
    {
        packs = directory.Packs.Missing(query, keys, series);
        grades = directory.Bms.Missing(query, keys, series);
        switch (availability)
        {
            case "direct":
                grades = grades.Where(g => !g.NeedsManualFiles).ToArray();
                break;
            case "partial":
                packs = packs.Where(p => directory.Packs.Installed(p) > 0).ToArray();
                grades = grades.Where(g => g.Installed > 0).ToArray();
                break;
            case "manual":
                packs = [];
                grades = grades.Where(g => g.NeedsManualFiles).ToArray();
                break;
        }
        int count = packs.Length + grades.Length;
        Batch = [];
        PackageCount = 0;
        if (series != "" && query == "" && availability == "" && count is > 1 and <= DownloadQueue.Capacity)
        {
            PackageCount = BmsOnly ? Offers(0, -1, false).Length : packs.Length;
            if (PackageCount is > 0 and <= DownloadQueue.Capacity)
                Batch = BmsOnly ? grades.Select(g => g.Id).ToArray() : packs.Select(p => p.SetId).ToArray();
        }
        return count;
    }

    internal int Position(int id)
    {
        int index = System.Array.FindIndex(grades, grade => grade.Id == id);
        return index < 0 ? -1 : packs.Length + index;
    }

    public int ForKey(string key) => requested.TryGetValue(key, out int id) ? id :
        DanPacks.All.FirstOrDefault(p => ChartOffer.OsuKey(p.SetId) == key)?.SetId ?? 0;

    public ChartOffer[] Offers(int id, int slot, bool remember = true)
    {
        if (id == 0 && remember && (Batch.Length == 0 || !BmsOnly)) return [];
        var pending = grades.Where(g => id == 0 || g.Id == id).SelectMany(g => g.Course.Songs
            .Select((s, i) => (g, s, i)).Where(t => !t.s.ManualOnly && g.Indices[t.i] < 0 &&
                (slot == -1 || t.i == slot)));
        return pending.Select(t => (t.g.Id, Item: BmsGradeDownloads.Offer(t.s, t.g.Course.Keys)))
            .GroupBy(x => x.Item.PackageKey).Select(group =>
            {
                if (remember) requested[group.Key] = group.First().Id;
                return group.First().Item with
                {
                    Difficulties = group.SelectMany(x => x.Item.Difficulties).Distinct().ToArray()
                };
            }).ToArray();
    }

    public Array<Dictionary> Maps(int setId)
    {
        Array<Dictionary> maps = [];
        if (packs.FirstOrDefault(p => p.SetId == setId) is not { } pack) return maps;
        foreach (var map in pack.Maps)
            maps.Add(new()
            {
                ["id"] = map.Id, ["version"] = map.Version, ["installed"] = directory.Packs.Installed(pack, map)
            });
        return maps;
    }

    public Array<Dictionary> Page(int first, int count)
    {
        Array<Dictionary> rows = [];
        int end = Math.Min(packs.Length + grades.Length, Math.Max(0, first) + Math.Clamp(count, 0, 12));
        for (int i = Math.Max(0, first); i < end; i++)
        {
            if (i < packs.Length)
            {
                var pack = packs[i];
                rows.Add(new()
                {
                    ["id"] = pack.SetId, ["key"] = ChartOffer.OsuKey(pack.SetId), ["keys"] = pack.Keys,
                    ["series"] = pack.Series, ["title"] = pack.Title, ["ranks"] = pack.Ranks,
                    ["total"] = pack.Maps.Count, ["installed"] = directory.Packs.Installed(pack)
                });
                continue;
            }

            var grade = grades[i - packs.Length];
            var course = grade.Course;
            Array<Dictionary> stages = [];
            for (int j = 0; j < course.Songs.Length; j++)
            {
                var song = course.Songs[j];
                var offer = BmsGradeDownloads.Offer(song, course.Keys);
                stages.Add(new()
                {
                    ["title"] = song.Title, ["artist"] = song.Artist, ["installed"] = grade.Indices[j] >= 0,
                    ["missing_samples"] = grade.MissingSamples[j], ["hash"] = song.Hash, ["key"] = offer.PackageKey, ["level"] = song.Level,
                    ["difference"] = song.Difference ? BmsGradeDownloads.PatternPage(song).AbsoluteUri : "",
                    ["event_page"] = BmsGradeDownloads.EventPage(song)?.AbsoluteUri ?? "",
                    ["sabun_url"] = song.SabunUrl,
                    ["work_url"] = song.WorkUrl, ["manual"] = song.Manual,
                    ["lookup"] = grade.BuiltIn && (song.Work == "" || song.Difference),
                    ["page"] = offer.Page!.AbsoluteUri
                });
            }
            rows.Add(new()
            {
                ["id"] = grade.Id, ["keys"] = grade.Keys, ["series"] = course.Series, ["ranks"] = course.Rank,
                ["built_in"] = grade.BuiltIn,
                ["title"] = $"{course.Series}  ·  {course.Rank}", ["stages"] = stages,
                ["total"] = stages.Count, ["installed"] = grade.Installed
            });
        }
        return rows;
    }
}
