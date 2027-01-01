using YokkoNeko.Core.Dans;

namespace YokkoNeko.Library.Dans;

// The early Extra courses change the order of skills between ranks. Match
// the four object counts too so that a different revision cannot inherit names.
internal static class MalodySetlists
{
    private static readonly (int[] Counts, string Names, string Order)[] V2 =
    [
        ([831,955,907,654], "Glitch Nerds|Borealis|Niflheimr|MOON!!", ""),
        ([1152,850,950,969], "Follow Tomorrow|Bronze Coffin|炯眼の絶対零度|Sakura Mirage", ""),
        ([1169,1142,974,1347], "Quon|原曲を切り刻む-|銀の風|Adjudicatorz-断罪-", ""),
        ([1416,1402,1685,1598], "天空の夜明け|VALLISTA|水晶世界 ～Fracture～|ZENITHALIZE", ""),
        ([1953,1372,2166,1667], "万吨匿名信|Chips of Notes|Despair of ELFERIA|Chronostasis", ""),
        ([1487,1424,1381,1587], "Sweet & Sweet CHERRY X|Akasagarbha|HELLO! EveryOne!|DAN_DATAErr0r", ""),
        ([1909,1814,1777,2681], "fairy stage|XROSS INFECTION|WAVE|Blue Zenith (Cut)", ""),
        ([1962,1067,2388,1772], "The Lost Dedicated|The party we have never seen|Finixe|Myosotis Ultimate Dream", ""),
        ([1799,2023,2283,1787], "Dusk|Panic! Pop'n! Picnic!|Kick-ass Kong-Fu Carnival (xi remix)|约束の君 (Cut)", ""),
        ([2659,2188,2194,2187], "追う者|Loli Fantasy|Daydream|Moon Gate", ""),
        ([2164,1952,1823,3249], "Border of Life|Scorpion Dance|The Island of Albatross [DELAY]|Beautiful Loli Thing", "Tech|Jack|Speed|Stream"),
        ([2871,2024,1871,2452], "Kitsune no Yomeiri|紫陽花 -AZISAI-|Love & Justice|message (Cut)", "Jack|Tech|Stream|Speed"),
        ([2327,1593,2166,2200], "Jumble Rumble|End Time|++|Crow Solace", "Jack|Speed|Stream|Tech"),
        ([2731,2653,2033,2796], "EDM Jumpers|[line-epsilon]|Contrapasso -paradiso-|YELL!", "Jack|Tech|Stream|Speed"),
        ([3229,2731,2561,2109], "Satori de Pon!|Legend of Seeker|水晶世界 ～Fracture～|Wizdomiot", "Stream|Jack|Speed|Tech"),
        ([1766,1860,3171,1680], "Sepia|Nopea|Satori Trisis|Rinjuu", "Jack|Speed|Stream|Tech"),
        ([2339,2461,2511,2177], "Paranoia|Boulafacet|Paraclete -Miracle-|夢見の少年", "Jack|Tech|Speed|Stream"),
        ([1929,2380,2710,4675], "Martial Arts|Gene Disruption|Paradigm Shift [D-CSC]|Death Melody", "Jack|Tech|Speed|Stream"),
        ([3987,1874,4363,3843], "Fragmentation|Nostos2021|Green-eyed Jealousy|SILENTDESERT", "Jack|Tech|Speed|Stream"),
        ([3468,3335,3698,5061], "only my railgun|Rengoku -purgatorium-|Blue Zenith|Inner Universe", "Jack|Tech|Speed|Stream")
    ];

    private static readonly string[] V3 =
    [
        "Ikitoshi Ikerumono|Rambling Pleat|Yi Meng Qian Xiao|White Eternity",
        "Rex Incognito|Koiseyo Otome|Break|KING",
        "Stargazer|Seyana|Love Emotion|Mermaid Girl",
        "Koi Kou Enishi|Onegai! Kon Kon Oinari-sama|The Last Page|Hoshi ga Furanai Machi",
        "Umiyuri Kaiteitan|Fire in the Sky|Icyxis|The Crimson Empire",
        "Platinum Disco|Cute na Kanojo|Reimei Sketchbook|Joker",
        "Chocolate Disco|Call Me, Beep Me (If You Wanna Reap Me)|DIE IN THE SEA|unhappy century",
        "Don't Stop The Music|Six Acid Strings|Arkadia [Illusion]|Valkyrie Revolutia",
        "Don't let you down|Yoru ni Kakeru|Snow Veil -Shoujo to Kemono no Mori-|Positive Dance Time",
        "Kikai Shoujo Gensou|Cold Planet|Stray Star|Unleashed World",
        "Hiensou|Rocky Buinne|Yue Ai Yue Ye|Spin Eternally",
        "Scorpion Dance|Tailin no Soul|Eiya no Parade|Onsoku Uchuu Ryokou",
        "Moments|Towards the Horizon|Torikago|Frontier Explorer",
        "Edison|INTERNET OVERDOSE|Euthanasia|Fin.ArcDeaR",
        "ZENITHALIZE|Asymmetrical Grooves|Pure Ruby|EVERLASTING HAPPiNESS",
        "Bring Our Ignition Back|Unsan-musho|Electric Angel|Kegare Naki Bara Juuji",
        "Defeat awaken battle ship|Extraction|Pastel Subliminal|Synthesized Fortress",
        "LiFE Garden|Alpha|Stay Alive (Zekk Remix)|Heaven's Fall",
        "Hayabusa|Shuu no hazama|Amatsukami|CRIMSON FIGHTER",
        "crazy_tek (DJ Noriken Remix)|Nhelv|Shuuten|Deadly force - Put an end",
        "Infinity Heaven|NEURO-CLOUD-9|Kizuato|Runengon"
    ];

    public static (string[] Titles, string[] Skills) Resolve(DanDefinition course, DanSong[] songs)
    {
        bool extra = course.Series.StartsWith("Malody Extra", StringComparison.Ordinal);
        if (songs.Length != 4 || course.Order < (extra ? 1 : 0) || course.Order > 10) return ([], []);
        int level = course.Order + (extra ? 10 : 0);
        if (course.Series.EndsWith(" v3", StringComparison.Ordinal))
            return (V3[level].Split('|'), level < 3 ? [] : ["Jack", "Tech", "Speed", "Stream"]);
        if (level == 0) return ([], []);
        var row = V2[level - 1];
        if (!row.Counts.SequenceEqual(songs.Select(s => s.Notes))) return ([], []);
        return (row.Names.Split('|'), row.Order.Length == 0 ? [] : row.Order.Split('|'));
    }
}
