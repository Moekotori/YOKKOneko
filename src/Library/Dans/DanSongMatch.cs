using System.Text.RegularExpressions;
using YokkoNeko.Core.Dans;
using YokkoNeko.Core.Play;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Dans;

// Recover an unlabelled stage from a local single-song chart. A matching
// duration or note count alone cannot establish an identity. Check every lane,
// including releases, relative to the first playable row.
internal static class DanSongMatch
{
    public static string Find(PlayChart full, DanSong song, IndexedChart[] charts, int[] candidates, CancellationToken token)
    {
        if (song.Notes < 12) return "";
        int attempts = 0;
        foreach (int id in candidates)
        {
            token.ThrowIfCancellationRequested();
            var item = charts[id];
            var m = item.Metadata;
            if (m.Keys != full.Keys || m.HasScratch || m.HoldCount is int holds && holds != song.Holds) continue;
            if (m.PlayableLengthMs is double length && Math.Abs(length - (song.EndMs - song.StartMs)) > 10) continue;
            if (++attempts > 4) break;
            try
            {
                var single = PlayFiles.ReadNotes(item, token);
                if (!Matches(full, song, single)) continue;
                if (Regex.IsMatch(m.Title, @"\bdans?\b|段位", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                {
                    var name = Regex.Replace(m.Difficulty, @"\s*~[^~]+~\s*(?:\(Marathon\))?\s*$", "").Trim();
                    return Regex.Replace(name, @"^(?:Extra|Regular)-(?:\d+|Final)\s+|\s+//.*$", "").Trim();
                }
                return string.IsNullOrWhiteSpace(m.TitleUnicode) ? m.Title : m.TitleUnicode;
            }
            catch (Exception e) when (ScanBuilder.FileError(e) || e is FormatException or OverflowException) { }
        }
        return "";
    }

    private static bool Matches(PlayChart full, DanSong song, PlayChart single)
    {
        if (single.Keys != full.Keys || single.Count != song.Notes) return false;
        int offset = song.StartMs - single.StartMs;
        for (int lane = 0; lane < full.Keys; lane++)
        {
            var notes = full.Lane(lane);
            var target = single.Lane(lane);
            int i = 0;
            foreach (ref readonly var n in notes)
            {
                if (n.StartMs < song.StartMs) continue;
                if (n.StartMs > song.EndMs) break;
                if (i >= target.Length || Math.Abs(n.StartMs - target[i].StartMs - offset) > 2 ||
                    Math.Abs(n.EndMs - target[i].EndMs - offset) > 2 || n.Kind != target[i].Kind) return false;
                i++;
            }
            if (i != target.Length) return false;
        }
        return true;
    }
}
