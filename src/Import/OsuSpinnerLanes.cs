namespace YokkoNeko.Import;

// In mania-specific .osu files the spinner's x coordinate is ignored. Only spinners
// advance this legacy FastRandom sequence. See ppy/osu ManiaBeatmapConverter and
// SpinnerPatternGenerator. The seed is part of the file's playback semantics.
internal struct OsuSpinnerLanes(double hp, double cs, double od, double ar)
{
    private uint a = unchecked((uint)((int)MathF.Round((float)hp + (float)cs) * 20 +
        (int)((float)od * 41.2) + (int)MathF.Round((float)ar)));
    private uint b = 842502087, c = 3579807591, d = 273326509;

    public int Next(int keys)
    {
        uint xor = a ^ (a << 11);
        (a, b, c, d) = (b, c, d, d ^ (d >> 19) ^ xor ^ (xor >> 8));
        return (int)(((ulong)(d & int.MaxValue) * (uint)keys) >> 31);
    }
}
