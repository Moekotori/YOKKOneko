using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

// One compact mask per difficulty in this exact Mod projection. Bit zero is
// reserved for LN. Unknown, unreadable and known-empty remain distinguishable.
internal sealed class PatternTags(int count, PlayableCache playables, ManiaModSet mods)
{
    private const int Known = 1 << 8, Unavailable = 1 << 9, Measured = 1 << 18;
    // Keep the display order in the same atomic word as the search flags.
    private const int PrimaryShift = 10, SecondaryShift = 14;
    private readonly Lazy<int[]> rows = new(() => new int[count]);
    private int remaining = count;
    private int revision;
    internal bool Complete => Volatile.Read(ref remaining) == 0;
    internal int Revision => Volatile.Read(ref revision);

    public static int Parse(string label) => label.Length > 11 ? 0 : label.ToLowerInvariant() switch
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

    public void Remember(int id, ChartPattern pattern)
    {
        int value = Mask(pattern) | ((int)pattern.Primary << PrimaryShift) | ((int)pattern.Secondary << SecondaryShift)
            | (pattern.Msd == null ? 0 : Measured);
        int before = Interlocked.Exchange(ref rows.Value[id], value);
        if (before == 0) Interlocked.Decrement(ref remaining);
        else if (before != value) Interlocked.Increment(ref revision);
    }

    // Persist only successful MinaCalc classifications. A missing native
    // library must not turn a structural estimate into a permanent rating.
    internal byte Export(int id)
    {
        int value = rows.IsValueCreated ? Volatile.Read(ref rows.Value[id]) : 0;
        return (value & Measured) == 0 ? (byte)0 :
            (byte)(((value >> PrimaryShift) & 7) | (((value >> SecondaryShift) & 7) << 3) | ((value & 1) << 6));
    }

    internal void Restore(int id, byte label)
    {
        int first = label & 7, second = (label >> 3) & 7;
        if (first == 0 || first == second || label > 127) return;
        int value = Mask((PatternSkill)first, (PatternSkill)second, (label & 64) != 0) | Measured
            | (first << PrimaryShift) | (second << SecondaryShift);
        if (Interlocked.CompareExchange(ref rows.Value[id], value, 0) == 0)
            Interlocked.Decrement(ref remaining);
    }

    public (PatternSkill Primary, PatternSkill Secondary) Labels(int id)
    {
        int value = rows.IsValueCreated ? Volatile.Read(ref rows.Value[id]) : 0;
        return ((PatternSkill)((value >> PrimaryShift) & 15), (PatternSkill)((value >> SecondaryShift) & 15));
    }

    internal static int Mask(ChartPattern pattern) =>
        Mask(pattern.Primary, pattern.Secondary, pattern.HoldRatio >= SkillStats.LongNoteRatio);

    private static int Mask(PatternSkill primary, PatternSkill secondary, bool ln)
    {
        int mask = Known;
        if (primary != PatternSkill.None) mask |= 1 << (int)primary;
        if (secondary != PatternSkill.None) mask |= 1 << (int)secondary;
        if (ln) mask |= 1;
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
            var pattern = ChartDifficulty.AnalyzePattern(chart, mods, token, calculator).Pattern;
            token.ThrowIfCancellationRequested();
            Remember(id, pattern);
        }
        catch (Exception e) when (ScanBuilder.FileError(e) || e is InvalidOperationException or FormatException or OverflowException)
        {
            if (Interlocked.CompareExchange(ref rows.Value[id], Unavailable, 0) == 0)
                Interlocked.Decrement(ref remaining);
        }
    }
}
