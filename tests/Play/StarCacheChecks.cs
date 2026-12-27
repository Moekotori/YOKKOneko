using System.Text;
using System.Text.Json;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

internal static class StarCacheChecks
{
    public static async Task Verify(string folder, SongIndex index, int id, string key, PlayChart fallback)
    {
        var file = Path.Combine(folder, "stars-v2.jsonl");
        var cache = new StarCache(folder);
        string Row(int end) => JsonSerializer.Serialize(new
        {
            Key = key,
            Value = new SongRating(new(3.42, 1, 2, 3, 4, 5), end, true, true) { Msd = [1, 2, 3] }
        });
        void VerifyEnd(int end)
        {
            var stars = new SongStars(index, cache, StarAlgorithm.Sunny, ManiaModSet.Empty, false);
            stars.Resolve(id, default, fallback);
            var row = stars.Get(id);
            if (row is not { HasMines: true, HasSv: true, Msd: [1, 2, 3] } || row.EndMs != end)
                throw new Exception("Lost a cached rating across a block boundary or cache expiry");
        }

        // BOM, long lines, CRLF, a split row, invalid JSON and a final line with no newline.
        File.WriteAllText(file, new string('x', 65500) + "\r\n" + Row(123) + "\n{bad", Encoding.UTF8);
        VerifyEnd(123);
        File.AppendAllText(file, "\n" + new string('x', 140000) + "\n" + Row(456));
        VerifyEnd(123);
        await cache.ReleaseAsync();
        VerifyEnd(456);
    }
}
