using System.Text.RegularExpressions;
using YokkoNeko.Core;
using YokkoNeko.Core.Dans;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Dans;

// A mapper named Dan, a single Marathon difficulty and a
// practice pack of the same rank are all common in ordinary libraries.
internal static class DanRecognition
{
    private const RegexOptions Flags = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private static readonly Regex Explicit = new(
        @"段位|段考|段認定|段认定|단위인정|단위 인정|단위 코스|(?:^|[^\p{L}])단위(?:$|[^\p{L}])|" +
        @"(?:第?[一二三四五六七八九十百初皆零〇0-9]+段|[中皆][伝传傳])(?:$|[\s・\]\-~認认])|" +
        @"(?:^|[^\p{L}])(?:4k|7k|ln|[0-9]+(?:st|nd|rd|th)?|alpha|beta|gamma|delta|epsilon|zenith|" +
        @"stellium|azimuth|regular|extra|insane|normal)[\s_-]*(?:dans?|kyu)(?:$|[^\p{L}])|" +
        @"(?:^|[^\p{L}])dan[\s_-]*(?:courses?|packs?|challenges?|exams?|test|v?[0-9]+|:|~)|" +
        @"\b(?:skill test|rank courses?|class courses?|dani nintei|dani-nintei)\b", Flags);
    private static readonly Regex DanWord = new(@"(?:^|[^\p{L}])dans?(?:$|[^\p{L}])", Flags);
    private static readonly Regex Rank = new(@"(?:^|[\s~\[\-])(?:[0-9]{1,2}(?:st|nd|rd|th)|alpha|beta|gamma|delta|epsilon|zenith|extra|intro|regular)(?:$|[\s~\]\-])", Flags);
    private static readonly Regex Practice = new(
        @"practice|\btraining\b|练习|練習|单曲包|單曲包|拆曲|单练|分曲包|연습|original rates?\b|" +
        @"(?:jack|tech(?:nical)?|speed|stream|stamina|stage\s*[0-9]+)\s*(?:map\s*)?(?:pack|compilation)|" +
        @"(?:v[0-9]+|dan)\s*-\s*(?:jack|tech(?:nical)?|stream|stamina|speed|starter)\b|" +
        @"\b(?:delete|placeholder|dummy|finalmaps|sample final map pack)\b|individual (?:song|map)s?", Flags);
    private static readonly Regex Stage = new(
        @"(?:\b(?:stage|song|track|round|map)\s*(?:#|no\.?)?\s*|第\s*)([0-9]{1,2})(?:\b|曲|首|关|關)", Flags);
    private static readonly Regex Ordinal = new(@"^\s*(?:#|\[)?([0-9]{1,2})(?:\]|\s*[.)#\-:：]\s+)", Flags);
    private static readonly Regex CelestialAudio = new(@"(?:^|[_\-])([0-9]{1,2})\.[a-z0-9]+$", Flags);

    public static bool Candidate(IndexedChart chart)
    {
        var m = chart.Metadata;
        if (m.Keys is not (4 or 7) || m.HasScratch || m.NoteCount is <= 1 ||
            m.Format is ChartFormat.Bms or ChartFormat.OsuStandard or ChartFormat.OsuTaiko or ChartFormat.OsuCatch) return false;
        return HasCourseMarker(chart) && !Practice.IsMatch(m.Title) && !Practice.IsMatch(m.Difficulty) &&
            (m.TitleUnicode == null || !Practice.IsMatch(m.TitleUnicode));
    }

    private static bool HasCourseMarker(IndexedChart chart)
    {
        var m = chart.Metadata;
        if (DanRuleBook.KnownSet(m) || Explicit.IsMatch(m.Title) || Explicit.IsMatch(m.Difficulty)
            || m.TitleUnicode is { } title && Explicit.IsMatch(title) || Explicit.IsMatch(m.Artist)) return true;

        bool anthology = m.Artist.Equals("Various Artists", StringComparison.OrdinalIgnoreCase) ||
            m.Artist.Equals("V.A.", StringComparison.OrdinalIgnoreCase);
        bool longMap = SongIndex.LengthMs(m) >= 225_000;
        bool course = m.Difficulty.Contains("marathon", StringComparison.OrdinalIgnoreCase) ||
            Rank.IsMatch(m.Difficulty) || Stage.IsMatch(m.Difficulty);
        if (DanWord.IsMatch(m.Title) && (anthology || course || longMap && m.Title.EndsWith(" Dan", StringComparison.OrdinalIgnoreCase))
            || DanWord.IsMatch(m.Difficulty) && (longMap && anthology || Rank.IsMatch(m.Difficulty))) return true;
        if (m.Osu is { } osu && (Explicit.IsMatch(osu.Source) || Explicit.IsMatch(osu.Tags) ||
            (longMap || course) && DanWord.IsMatch(osu.Tags))) return true;
        if (chart.Source != ChartSource.Lazer && (course || longMap))
        {
            string file = chart.File.Entry ?? chart.File.Path;
            if (Explicit.IsMatch(Path.GetFileNameWithoutExtension(file)) ||
                Explicit.IsMatch(Path.GetFileName(Path.GetDirectoryName(file)) ?? "") ||
                chart.File.Entry != null && Explicit.IsMatch(Path.GetFileNameWithoutExtension(chart.File.Path))) return true;
        }
        return false;
    }

    public static (int Number, string Name, string Group)? Part(IndexedChart chart, DanDefinition definition)
    {
        var m = chart.Metadata;
        if (definition.Rules.Family == DanFamily.Celestial)
        {
            var audio = CelestialAudio.Match(m.AudioName ?? "");
            int n = audio.Success ? int.Parse(audio.Groups[1].Value) + 1 : 0;
            int hash = m.Difficulty.IndexOf('#');
            return (n, m.Difficulty[(hash + 1)..].Trim(), definition.Rank);
        }
        if (definition.Rules.Family != DanFamily.Local || m.Difficulty.Contains("marathon", StringComparison.OrdinalIgnoreCase))
            return null;
        // Require a real sequence marker. Regular-1, Regular-2 etc. are full
        // courses, while "Alpha - Stage 1" and "Alpha - Stage 2" form one.
        string source = m.Difficulty;
        var stage = Stage.Match(source);
        if (!stage.Success) stage = Ordinal.Match(source);
        if (!stage.Success)
        {
            source = m.Title;
            stage = Stage.Match(source);
        }
        if (!stage.Success || int.Parse(stage.Groups[1].Value) is not (>= 1 and <= DanSegments.Limit)) return null;
        string part = source[(stage.Index + stage.Length)..].Trim(' ', '-', '~', '·', ':', '：', ']', '/');
        string rank = source[..stage.Index].Trim(' ', '-', '~', '·', ':', '：', '[', '/');
        if (source == m.Difficulty)
        {
            string edition = m.Title;
            if (!Explicit.IsMatch(edition) && !DanWord.IsMatch(edition))
            {
                string folder = Path.GetFileName(Path.GetDirectoryName(chart.File.Entry ?? chart.File.Path)) ?? "";
                if (Explicit.IsMatch(m.Artist)) edition = m.Artist;
                else if (Explicit.IsMatch(folder)) edition = folder;
                else if (m.Osu is { } osu && Explicit.IsMatch(osu.Source)) edition = osu.Source;
                else if (Explicit.IsMatch(rank)) edition = "";
            }
            rank = (edition + " " + rank).Trim();
        }
        if (rank.Length == 0) rank = m.Artist;
        if (part.Length == 0) part = source == m.Difficulty ? m.Title : m.Difficulty;
        return (int.Parse(stage.Groups[1].Value), part, rank);
    }
}
