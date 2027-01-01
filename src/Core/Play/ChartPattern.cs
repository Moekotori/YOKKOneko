using System.Numerics;

namespace YokkoNeko.Core.Play;

// Nonzero values follow the MinaCalc skillset order. Index zero is its overall
// difficulty and must never compete with a skill for the chart label.
public enum PatternSkill { None, Stream, Jumpstream, Handstream, Stamina, Jack, Chordjack, Technical }

public readonly record struct ChartPattern(PatternSkill Primary, PatternSkill Secondary, double HoldRatio,
    float[]? Msd)
{
    public static ChartPattern Estimate(PatternRows input, float[]? msd)
    {
        if (input.Rows.Length < 8) return new(PatternSkill.None, PatternSkill.None, input.HoldRatio, null);
        if (msd is { Length: 8 } && msd[0] > 0 && Array.TrueForAll(msd, x => float.IsFinite(x) && x >= 0))
        {
            int first = 1, next = 2;
            if (msd[next] > msd[first]) (first, next) = (next, first);
            for (int i = 3; i < msd.Length; i++)
            {
                if (msd[i] > msd[first]) (first, next) = (i, first);
                else if (msd[i] > msd[next]) next = i;
            }
            if (msd[first] > 0)
                return new((PatternSkill)first, msd[next] >= .9 * msd[first] ? (PatternSkill)next : PatternSkill.None,
                    input.HoldRatio, msd);
        }
        return new(FromShape(input), PatternSkill.None, input.HoldRatio, null);
    }

    // A structural estimate for charts without MSD. Count adjacent presses, not
    // arbitrary repeats across a rest. Never present these fractions as skill ratings.
    private static PatternSkill FromShape(PatternRows input)
    {
        int jumps = 0, hands = 0, repeats = 0, chordRepeats = 0, links = 0, changes = 0;
        float previousGap = 0;
        var rows = input.Rows;
        for (int i = 0; i < rows.Length; i++)
        {
            int width = BitOperations.PopCount(rows[i].Mask);
            if (width >= 2) jumps++;
            if (width >= 3) hands++;
            if (i == 0) continue;
            float gap = (rows[i].Seconds - rows[i - 1].Seconds) / input.Rate;
            if (gap > .35f)
            {
                previousGap = 0;
                continue;
            }
            links++;
            if (previousGap > 0 && Math.Abs(gap - previousGap) > .3f * previousGap) changes++;
            previousGap = gap;
            if (gap > .23f || (rows[i].Mask & rows[i - 1].Mask) == 0) continue;
            repeats++;
            if (width > 1 && BitOperations.PopCount(rows[i - 1].Mask) > 1) chordRepeats++;
        }
        if (links >= 4)
        {
            if (chordRepeats >= .35 * links) return PatternSkill.Chordjack;
            if (repeats >= .35 * links) return PatternSkill.Jack;
            if (changes >= .45 * links) return PatternSkill.Technical;
        }
        if (hands >= .15 * rows.Length) return PatternSkill.Handstream;
        if (jumps >= .15 * rows.Length) return PatternSkill.Jumpstream;
        return links >= 4 ? PatternSkill.Stream : PatternSkill.None;
    }
}
