using System.Text.RegularExpressions;
using YokkoNeko.Core;
using YokkoNeko.Core.Dans;

namespace YokkoNeko.Library.Dans;

// Metadata only. No media, chart timings or playback assumptions are bundled.
// See docs/maps/dans.md for the sources and edition differences.
internal static class DanSongTitles
{
    // Offline or mounted editions can be missing the mapper's four title tags.
    // The two editions of 6th deliberately have different third songs.
    private static string[] Reform(ChartMetadata chart, int order)
    {
        // The original DDMythical Zeta is unrelated to Emik's sample and
        // Thaumiel's newer Finalmaps. Never apply this list by rank alone.
        if (order == 105 && chart.NoteCount == 11_056 &&
            chart.Creator.Equals("DDMythical", StringComparison.OrdinalIgnoreCase) &&
            chart.Title.Contains("3rd Pack", StringComparison.OrdinalIgnoreCase))
            return ["A Fool Moon Night", "Flex 36", "Uninstall", "Reform Stamina Mega Mix"];
        bool first = chart.BeatmapSetId == 1079991 || chart.Title.Contains("1st Pack", StringComparison.OrdinalIgnoreCase);
        bool second = chart.BeatmapSetId == 1079998 || chart.Title.Contains("2nd Pack", StringComparison.OrdinalIgnoreCase);
        if (!first && !second) return [];
        string names = order switch
        {
            -9 => "Yuriyurarararayuruyuri Daijiken|Ultimate Ascension|Sounds of Summer|Redo",
            -8 => "Kotonoha|This Will Be The Day|Belly Flopper|Identic Conflict",
            -7 => "A Little Piece of Heaven|Romancing Layer|Chinese Restaurant|anemone",
            1 => "Miracle Chance|Want U 2|Shelter|Tomorrow Perfume tpz despair",
            2 => "Flashes|Vermilion|Snow Storm -Euphoria-|Eternal Drain",
            3 => "Dimension Tripper!!!!|Kirilian Shores|Entelechia|True Blue",
            4 => "It's Time to Party!!|Ephemera|Shannon's Theorem|Angel of Darkness",
            5 => "Energy Flower 3007|Last Star in the Universe|Palette GAMMA|Elektrick U-Phoria",
            6 when first => "Sweet & Sweet Cherry X|The Bird's Midair Heatstroke|SOS|M-A",
            6 => "Sweet & Sweet Cherry X|The Bird's Midair Heatstroke|Luv * Lab * Poison * 22ate!|M-A",
            7 => "Last Chance|WAVE|We Eat at Five Five Five (Guys)|Hymn",
            8 => "To The Limit|Reluctantly Accepting Temporary Overexhaustion|Trickstarz|Anguish",
            9 => "Can't Take my Eyes off of you|Cicadidae|Disconnected Trance|Firmament Castle \"Velier\"",
            10 => "The Lost Dedicated|Rave 7|Oh Curry! v. dumbstreamz|Chandelier",
            100 => "Dark Sambaland|Odoru Misushibuki|Makiba|LazorBeamz",
            101 => "Paradigm Shift|Blue Planet|Amber Starlight|Time to say Goodbye",
            102 => "Break|Fastest Crash|Reflec Streamz|We Luv Lama",
            103 => "Aquaris|Crescent Moon Island Boss Theme|Volcanic|Future Dominators",
            104 => "Rose Quartz|Forgotten|Mario Paint|Hitsugi to futago",
            _ => ""
        };
        return names.Length == 0 ? [] : names.Split('|');
    }

    private static readonly string[] Ln4 =
    [
        "",
        "Hitorigoto|Dango Daikazoku|Nerevar Rising|TRICKL4SH 220",
        "Doki Doki Literature Club!|SPF 420|Heartbeats|Rockhill",
        "aura|silver temple|i use raw expectation to unlock placebo.|OVERDRIVERS",
        "Otenba Koimusume|Gee|future gazer|#FairyJoke #SDVX_Edit",
        "Pink Gold|MilK|Promise|Blacksphere",
        "Koborezu no Negaigoto|Power To Progress|Mousou Express [Remix]|Berry Go!!",
        "Rock It|On the FM|<3|Tsumibito",
        "Missing Banquet|Shotgun Senorita [Zardonic Remix]|Sakase natsuzora, koi no hana.|Owari to Hajimari no Oto",
        "Dodger's Gadget|Raijin no Hidariude|cold planet|Ordinary world",
        "towa no maigo|Dopamine|Sakura Trip|Element of SPADA",
        "Enigma|Avalon no oka|Love is War|asphyxia",
        "Carnation (ck remix)|No. 6|ENDYMION|infinite synthesis",
        "Kyouki Ranmai|Intersect Thunderbolt -Remix|Literal Crystal In The Cyphisonia|NEURO-CLOUD-9",
        "Mare Nectaris|Nhelv|Indomitable Spirit [Hommarju Remix]|The lost",
        "Kodoku no Kakurenbo|Inaiinai isonshou|White Hair Little Swords Girl|NUCLEAR-STAR"
    ];

    private static readonly string[] Regular7 =
    [
        "Anemone|Who You Evidently Thought Was Me|End Time|Yuki wa Doko ni? Kimi no Mune ni!",
        "dir|.357 Magnum|Aragami|Tsuki -Yue-",
        "Best Cytus Compilation|Schur's Theorem|Hesperides|Gypsy Tronic",
        "Haryu|Electro Peaceful|Altale|CHEVRON",
        "MEGALOVANIA|My Son, the Leopard|ETERNAL DRAIN|electro peaceful (8bit)",
        "AciculignosA|Passage D|Speed of Link|Blue Planet",
        "Gabberse Town|Isometry|44river|Imperishable Night 2006 (2016 Refine)",
        "Sudden Romance|Rengoku -Purgatorium-|Witches Brew|Out Of The Blue",
        "Overworld|Bangin' Burst|Yozakura|Tiny Tales Continue",
        "gazer|Ubiquity|Mario Paint (Time Regression Mix for BMS)|The Solace of Oblivion",
        "SAMBA LAND|Toki (maidable Remix)|Blue-White Crazystars|Fox4-Raize-",
        "Identity Part 4|EGOISM 440|Vertex GAMMA|Paraclete",
        "TENSHI (True Final Boss)|najimi breakers|Nijuu|Finixe",
        "Icicle Stinger|Rinjuu|Der Wald|We Want To Run",
        "EXILE|Wanderflux|P8107|Triumphal Return"
    ];

    private static readonly string[] Ln7 =
    [
        "Crayon Tulip|lit(var)|Reimu-instrumental-|if Hitori Omou",
        "Mawaru Sora Usagi|The First Layer|Portamento|Dango Daikazoku Mix Piano",
        "Mr. Darling|Take It to the Limit|Yumeoi|HARAJUKU IYAHOI",
        "athletic meet of sound toy|Panic Holic|XROSS INFECTION|12:30",
        "Doku Ryuu no Kobura|The Limbo|Be Happy☆|Main Theme",
        "Chocolate Disco|Oath Nova Apocalypse|SAVIOR OF SONG|inside",
        "Lune|Trockne Blumen, Variation 5|Chiisana Boukensha|in flight (zygani Remix)",
        "YES or YES|Towards the Horizon|brave heart|Rockhill",
        "Imprinting|Sailing Force|Heart|Romancing Layer",
        "New Gravity|Enigma|Hustle Beat!!|Onigami",
        "SpaceLand TOYBOX|CODE -CRiMSON-|attack in the minor key|Internet bitch P*Light Remix",
        "quaver|Hellfire|Pure Ruby|Schrodinger no neko",
        "JOMANDA|Big Brother|licca|Zettai Reido",
        "Redshift|Dement ~After Legend~|Black Lotus|Alexandrite",
        "Decoy|Unleashed World|Nibelungen|Lancelot ~Flame of the Rebellion~"
    ];

    private static readonly Regex Tracks = new(@"(?:^|\s)(?:tracks?|songs?|setlist|曲目|曲单|曲順)\s*[:=：]\s*(.+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string[] Read(ChartMetadata m, DanDefinition definition)
    {
        string tags = m.Osu?.Tags ?? "";
        foreach (string text in new[] { tags, m.Osu?.Source ?? "", m.Difficulty, m.Title })
            if (Tracks.Match(text) is { Success: true } list && Split(list.Groups[1].Value) is { Length: > 1 } names)
                return names;
        int order = definition.Order;
        if (definition.Rules.Family == DanFamily.Reform)
            return Split(tags) is { Length: 4 } reform ? reform : Reform(m, order);
        if (definition.Rules.Family == DanFamily.LongNoteV2)
        {
            if (definition.Rank.Contains("yokaze", StringComparison.OrdinalIgnoreCase))
                return ["Protoflicker", "Cinderella Cage -Trancecore Mix-", "Lancelot -Flame of the Rebellion-", "R U Still xxxx?"];
            if (order is >= 1 and <= 15) return Ln4[order].Split('|');
        }
        if (definition.Rules.Family == DanFamily.Jinjin)
        {
            if (definition.Series == "Jinjin Kyu")
                return order == 0 ? ["SLEEPING WITH YOU", "Credits", "Space Inst.", "The Beginning"] : [];
            string[] ranks = ["Gamma", "Azimuth", "Zenith", "Stellium"];
            int extra = Array.FindIndex(ranks, x => definition.Rank.Contains(x, StringComparison.OrdinalIgnoreCase));
            int index = extra < 0 ? order : extra + 11;
            if (index is >= 0 and <= 14)
                return (definition.Series == "Jinjin LN" ? Ln7 : Regular7)[index].Split('|');
        }
        if (tags.Contains('|') || tags.Contains(" // ") || tags.Contains("、"))
            return Split(tags);
        return [];
    }

    private static string[] Split(string list)
    {
        if (list.Length is 0 or > 4096) return [];
        string[] separators = ["|", " // ", ";", "；", "、", " → ", " / ", ",", "，"];
        foreach (var separator in separators)
        {
            if (!list.Contains(separator, StringComparison.Ordinal)) continue;
            var values = list.Split(separator, StringSplitOptions.TrimEntries);
            if (values.Length is > 1 and <= DanSegments.Limit && values.All(v => v.Length is > 0 and <= 180))
                return values;
        }
        return [];
    }

    public static string[] Skills(DanDefinition course) => course.Rules.Family switch
    {
        DanFamily.Reform => ["Jack", "Tech", "Speed", "Stamina"],
        DanFamily.LongNoteV2 => ["Hybrid", "Jack / Tech", "Jumpstream / Wall", "Speed"],
        DanFamily.Jinjin when course.Series == "Jinjin Kyu" => ["Singles", "Hybrid", "Chords", "LN"],
        DanFamily.Jinjin when course.Series == "Jinjin LN" => ["General", "Tech", "Inverse", "Release"],
        DanFamily.Jinjin => ["Jack", "Tech", "Speed", "Consistency"],
        DanFamily.Diadia => ["Chord", "LN", "Stream", "Hybrid"],
        DanFamily.Xfpsb => ["Hybrid", "Technical", "LN Wall", "Speed"],
        DanFamily.Signicial when course.Rules.Master > 0 => ["Jack", "Tech", "Speed", "Stamina"],
        _ => []
    };
}
