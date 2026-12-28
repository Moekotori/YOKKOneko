namespace YokkoNeko.Core.Play;

// beatoraja JudgeProperty. Distances here use the
// player's perspective (early, late), the reverse of the signed Java tables.
internal static class BmsTiming
{
    public const int MaxPercent = 1000;

    public static HitWindows Windows(JudgementProfile profile, bool tail, double factor, bool scratch = false)
    {
        bool five = profile.Style == JudgeStyle.Bms5;
        int extra = scratch ? 10 : 0;
        var bad = five ? new HitWindow((tail ? 250 : 150) + extra) : new HitWindow(220 + extra, 280 + extra);
        // FIVEKEYS long scratch has a raw 110 ms GOOD, clamped up to GREAT by JudgeWindowRule.
        int third = tail ? (five && scratch ? 160 : 200 + extra) : (five ? 100 : 150) + extra;
        var windows = new HitWindows(new((tail ? 120 : 20) + extra),
            new((five ? 50 : 60) + (tail ? 100 : 0) + extra), new(third), bad);
        int percent = profile.BmsPercent ?? (profile.Level + 1) * 25;
        return windows.Scale(percent / 100d * factor);
    }
}
