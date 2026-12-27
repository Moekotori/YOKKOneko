using System.Text.RegularExpressions;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

public sealed record DanDefinition(string Series, string Rank, DanRules Rules, int Order = 0, int ExpectedSongs = 0);

// Map a course to its published rule set only after the catalogue has excluded
// practice packs. Set IDs recognise translated exports. Names cover offline packs.
public static class DanRuleBook
{
    private static readonly string[] CelestialTiers =
        ["Beginner", "Intermediate", "Expert", "Mastery", "Ascension", "Transcendence", "Singularity"];
    private static readonly string[] Elements = ["Earth", "Water", "Fire", "Air", "Spirit"];
    private static readonly string[] Extras = ["Alpha", "Beta", "Gamma", "Delta", "Epsilon", "Zeta",
        "Azimuth", "Zenith", "Stellium"];
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex RankNumber = new(@"(?:^|[^\p{L}\d])([0-9]{1,3})(?:st|nd|rd|th|段|级|級|\b)", Flags);
    private static readonly Regex Marathon = new(@"\s*[\[(]?\s*(?:marathon|full course)\s*[\])]?\s*$", Flags);
    private static readonly Regex CelestialName = new(@"\bCelestial\s*[\-~:]?\s*(\w+)[\s\-]+(IV|III|II|I|V)\b", Flags);
    private static readonly Regex LongNote = new(@"\bLN\b|long[ -]?note|长条|長條", Flags);
    private static readonly Regex DanWord = new(@"(?:^|[^\p{L}])dans?(?:$|[^\p{L}])|段位", Flags);
    private static readonly Regex LnCourse = new(
        @"(?:^|[^\p{L}])(?:4k[\s_-]*)?(?:LN|long[ -]?note)[\s_-]+dans?(?:[\s_-]+courses?)?[\s_-]*v\.?2\b", Flags);
    private static readonly Regex AdvertisedTarget = new(@"(?:clear|pass|acc(?:uracy)?|合格线?|通过|達成|过段|通关)[\s:=≥>：]*(100|\d{2}(?:\.\d{1,2})?)\s*[%％]", Flags);

    public static bool KnownSet(ChartMetadata m) => m.Format switch
    {
        ChartFormat.OsuMania => m.BeatmapSetId is 1079991 or 1079998 or 891143 or 891152 or 891157 or
            891164 or 1116467 or 450069 or 451788 or 930218 or 450649 or 895138 or 1220647 or 1061136 or
            1701116 or 1508428 or 1508440,
        ChartFormat.Malody => m.BeatmapSetId is 1000 or 2000 or 5000 or 6000,
        _ => false
    };

    public static DanDefinition Identify(ChartMetadata m, JudgeStyle preference, bool mobile = false)
    {
        var title = m.Title;
        var rank = Marathon.Replace(m.Difficulty, "").Trim(' ', '~', '～');
        if (rank.Length == 0) rank = title;
        var set = m.Format == ChartFormat.OsuMania ? m.BeatmapSetId : null;
        var malody = m.Format == ChartFormat.Malody ? m.BeatmapSetId : null;
        string label = $"{title} {rank}";
        bool Has(string term) => label.Contains(term, StringComparison.OrdinalIgnoreCase);
        bool Named(string term) => title.Contains(term, StringComparison.OrdinalIgnoreCase);
        int number = RankNumber.Match(rank) is { Success: true } match ? int.Parse(match.Groups[1].Value) : -1;
        int order = number >= 0 ? number : 100 + Array.FindIndex(Extras, name => rank.Contains(name, StringComparison.OrdinalIgnoreCase));
        const JudgeStyle stable = JudgeStyle.OsuStable;
        const DanPause never = DanPause.Never;
        bool ln = LongNote.IsMatch(label);
        bool dan = DanWord.IsMatch(label);

        if (m.Keys == 4)
        {
            if (set is 1079991 or 1079998 || Regex.IsMatch(label, @"\breform\b", Flags) && dan)
            {
                bool intro = Has("intro");
                return new("REFORM", rank, new(DanFamily.Reform, intro ? 9500 : 9600, stable, never),
                    intro ? order - 10 : order, 4);
            }
            if (set is 891143 or 891152 or 891157 or 891164 or 1116467 ||
                LnCourse.IsMatch(label) && !Has("malody"))
                return new("LN Dan v2", rank, new(DanFamily.LongNoteV2, 9700, JudgeStyle.OsuLazer, never), order, 4);
            if (set is 1508428 or 1508440 || malody is 1000 or 2000 or 5000 or 6000 ||
                (Has("malody") || m.Format == ChartFormat.Malody) &&
                (Has("regular") || Has("extra") || Has("常规") || Has("发狂")) && (dan || Has("段")))
            {
                bool extra = set == 1508440 || malody is 1000 or 6000 || Has("extra") || Has("发狂");
                bool v3 = malody is 5000 or 6000 || Has("v3") || Has("v.3");
                bool v2 = set is 1508428 or 1508440 || malody is 1000 or 2000 || Has("v2") || Has("v.2");
                return new("Malody " + (extra ? "Extra" : "Regular") + (v3 ? " v3" : v2 ? " v2" : ""), rank,
                    new(DanFamily.Malody, extra ? 9600 : 9500, mobile ? JudgeStyle.MalodyV : JudgeStyle.MalodyPc, never)
                        { MalodyV3 = v3 }, extra && Has("final") ? 10 : order, 4);
            }
            if (CelestialName.Match(title) is { Success: true } celestial && dan)
            {
                int tier = Array.FindIndex(CelestialTiers, t => t.Equals(celestial.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
                int level = Array.IndexOf(new[] { "I", "II", "III", "IV", "V" }, celestial.Groups[2].Value.ToUpperInvariant());
                if (tier >= 0 && level >= 0)
                    return new("Celestial", $"{CelestialTiers[tier]} {celestial.Groups[2].Value.ToUpperInvariant()}",
                        DanRules.Celestial(tier, preference == JudgeStyle.OsuLazer), tier * 5 + level, 1);
            }
            if (Named("Signicial") && (dan || Named("course")))
            {
                int element = Array.FindIndex(Elements, name => rank.Contains(name, StringComparison.OrdinalIgnoreCase)) + 1;
                if (element > 0 && Named("intro"))
                    return new("Signicial", rank, new(DanFamily.Signicial, element == 5 ? 9600 : 9500, stable, DanPause.Anytime)
                        { Element = element }, element - 10, 3);
                int master = Named("Beginner") ? 9980 : Named("Advanced") ? 9950 : Named("Expert") ? 9900 :
                    Named("Final") && !Named("Extra") ? 9800 : Named("Extra") ? 9700 : 0;
                if (master != 0)
                    return new("Signicial", rank, new(DanFamily.Signicial, 9600, stable, DanPause.Anytime)
                        { Master = master }, order, 4);
            }
        }
        if (m.Keys == 7)
        {
            bool officialArtist = m.Artist.Equals("osu!mania 7K Dan Course", StringComparison.OrdinalIgnoreCase);
            if (set is 450069 or 451788 or 930218 or 450649 or 895138 or 1220647 or 1061136 or 1701116 ||
                officialArtist || (m.Creator.Equals("Jinjin", StringComparison.OrdinalIgnoreCase) || Named("Jinjin")) &&
                (dan || Has("kyu")))
            {
                bool kyu = set == 1701116 || Has("kyu");
                ln = set is 450649 or 895138 or 1220647 || ln;
                return new("Jinjin " + (kyu ? "Kyu" : ln ? "LN" : "Regular"), rank,
                    new(DanFamily.Jinjin, ln || kyu ? 9500 : 9600, stable, DanPause.BetweenSongs), order, 4);
            }
            if (Has("RGVL") && dan)
                return new(ln ? "RGVL LN" : "RGVL Regular", rank, new(DanFamily.Rgvl, ln ? 9500 : 9600,
                    stable, Regex.IsMatch(label, @"\bET\b", Flags) ? never : DanPause.BetweenSongs), order);
        }
        int target = 9600;
        string hints = $"{label} {m.Osu?.Tags} {m.Osu?.Source}";
        var goal = AdvertisedTarget.Match(hints);
        if (goal.Success && decimal.TryParse(goal.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var percent) &&
            percent is >= 10 and <= 100) target = (int)(percent * 100);
        var style = m.Format switch
        {
            ChartFormat.Malody => JudgeStyle.MalodyPc, ChartFormat.Quaver => JudgeStyle.Quaver,
            ChartFormat.Etterna => JudgeStyle.Etterna, ChartFormat.Bms => JudgeStyle.Bms7,
            _ => preference == JudgeStyle.OsuLazer ? JudgeStyle.OsuLazer : stable
        };
        var pause = Regex.IsMatch(hints, @"no[\s_-]*paus(?:e|ing)|禁(?:止)?暂停|不可暫停|一時停止禁止", Flags)
            ? never : DanPause.Anytime;
        return new(title, rank, new(DanFamily.Local, target, style, pause), order);
    }
}
