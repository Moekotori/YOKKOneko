using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

// One compact mask per difficulty in this exact Mod projection. Bit zero is
// reserved for LN. Unknown, unreadable and known-empty remain distinguishable.
internal sealed class PatternTags(int count, PlayableCache playables, ManiaModSet mods)
{
    private const int Known = 1 << 8, Unavailable = 1 << 9;
    private readonly Lazy<int[]> rows = new(() => new int[count]);

    public static int Parse(string label) => label.ToLowerInvariant() switch
    {
        "ln" or "hold" or "longnote" or "长条" => 1,
        "stream" or "流" => 1 << (int)PatternSkill.Stream,
        "jumpstream" or "chordstream" or "js" => 1 << (int)PatternSkill.Jumpstream,
        "handstream" or "bracketing" or "hs" => 1 << (int)PatternSkill.Handstream,
        "stamina" or "耐力" => 1 << (int)PatternSkill.Stamina,
        "jack" or "jackspeed" or "纵连" => 1 << (int)PatternSkill.Jack,
        "chordjack" or "cj" => 1 << (int)PatternSkill.Chordjack,
        "technical" or "tech" or "技术" => 1 << (int)PatternSkill.Technical,
        _ => 0
    };

    public bool Pending(int id) => !rows.IsValueCreated || Volatile.Read(ref rows.Value[id]) == 0;

    public void Remember(int id, ChartPattern pattern) => Volatile.Write(ref rows.Value[id], Mask(pattern));

    internal static int Mask(ChartPattern pattern)
    {
        int mask = Known;
        if (pattern.Primary != PatternSkill.None) mask |= 1 << (int)pattern.Primary;
        if (pattern.Secondary != PatternSkill.None) mask |= 1 << (int)pattern.Secondary;
        if (pattern.HoldRatio >= SkillStats.LongNoteRatio) mask |= 1;
        return mask;
    }

    public bool Contains(int id, int bit) => (Volatile.Read(ref rows.Value[id]) & bit) != 0;

    public bool Matches(int id, SongTerm term) => MatchesMask(Volatile.Read(ref rows.Value[id]), term);

    internal static bool MatchesMask(int value, SongTerm term) =>
        (value & Known) != 0 && term.Number > 0 && ((value & (int)term.Number) != 0) != (term.Op == "!=");

    public void Resolve(int id, MsdCalculator? calculator, CancellationToken token)
    {
        if (!Pending(id)) return;
        try
        {
            var chart = playables.ForFilter(id, token);
            var pattern = PatternHistory.Measure(chart, mods, calculator, token);
            token.ThrowIfCancellationRequested();
            Remember(id, pattern);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is InvalidOperationException or FormatException or OverflowException)
        {
            Interlocked.CompareExchange(ref rows.Value[id], Unavailable, 0);
        }
    }
}
